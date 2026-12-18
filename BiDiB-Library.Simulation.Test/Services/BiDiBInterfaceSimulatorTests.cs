using System.Collections.Concurrent;
using System.Diagnostics;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Models.Messages.Input;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.VehicleTracks;
using org.bidib.Net.Simulation.Services;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Services;

[TestClass]
[TestCategory(TestCategory.IntegrationTest)]
public class BiDiBInterfaceSimulatorTests : TestClass
{
    private static SimulationDefinition3 CreateMultiNodeDefinition(byte node1BmSize = 16, byte node4BmSize = 16)
    {
        return new SimulationDefinition3
        {
            BidibNode = new BidibSimulationNode
            {
                Address = "0",
                UniqueId = 0x05000D72000000L,
                ClassName = "org.bidib.Net.Simulation.Models.Nodes.OneHub",
                ProductName = "BiDiB-IF2",
                SubNodes =
                [
                    CreateFeedbackSubNode("1", 0x05000D01000001L, node1BmSize),
                    CreateFeedbackSubNode("4", 0x05000D01000004L, node4BmSize)
                ]
            }
        };
    }

    private static BidibSimulationNode CreateFeedbackSubNode(string address, long uniqueId, byte bmSize)
    {
        return new BidibSimulationNode
        {
            Address = address,
            UniqueId = uniqueId,
            ClassName = "org.bidib.Net.Simulation.Models.Nodes.SimulationNode",
            ProductName = $"FeedbackNode-{address}",
            Features = bmSize > 0
                ? [new Feature { FeatureId = (byte)BiDiBFeature.FEATURE_BM_SIZE, Value = bmSize }]
                : []
        };
    }

    private static BiDiBInterfaceSimulator CreateSimulator(out MessageFactory messageFactory)
    {
        var factory = new MessageFactory(NullLogger<MessageFactory>.Instance);
        messageFactory = factory;
        var extractorMock = new Mock<IBiDiBMessageExtractor>();
        extractorMock
            .Setup(x => x.ExtractMessage(It.IsAny<byte[]>(), It.IsAny<bool>()))
            .Returns((byte[] bytes, bool _) => [factory.CreateInputMessage(bytes)]);
        var nodeFactory = new SimulationNodeFactory(NullLogger<SimulationNodeFactory>.Instance);
        return new BiDiBInterfaceSimulator(extractorMock.Object, nodeFactory, useMessageSecurity: false, NullLoggerFactory.Instance);
    }

    private static void EnableDccOnNodes(BiDiBInterfaceSimulator simulator, params byte[][] nodeAddresses)
    {
        byte seq = 1;
        foreach (var address in nodeAddresses)
        {
            simulator.ProcessMessage(BiDiBMessageGenerator.GenerateMessage(address, BiDiBMessage.MSG_SYS_ENABLE, seq++));
            simulator.ProcessMessage(BiDiBMessageGenerator.GenerateMessage(
                address,
                BiDiBMessage.MSG_CS_SET_STATE,
                seq++,
                (byte)CommandStationState.BIDIB_CS_STATE_GO));
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        while (!condition() && sw.Elapsed < timeout)
        {
            await Task.Delay(50).ConfigureAwait(false);
        }
    }

    [TestMethod]
    public async Task Start_ShouldRunLoadedTracksAndGenerateMissingVehiclesUpTo10_WhenFewerThan10VehicleTracksAreLoaded()
    {
        // Arrange: only 1 vehicle (address 3) defined on node 1 ports 0..1
        using var simulator = CreateSimulator(out var messageFactory);
        var receivedMessages = new ConcurrentBag<BiDiBInputMessage>();
        simulator.DataReceived = bytes =>
        {
            var msg = messageFactory.CreateInputMessage(bytes);
            if (msg != null)
            {
                receivedMessages.Add(msg);
            }
        };

        simulator.Load(CreateMultiNodeDefinition(node1BmSize: 16, node4BmSize: 8));
        simulator.LoadVehicleTracks(new VehicleTrackConfig
        {
            Vehicles =
            [
                new VehicleDefinition
                {
                    Address = 3,
                    MinDwellSeconds = 1,
                    MaxDwellSeconds = 1,
                    Track =
                    [
                        new TrackSegment { NodeAddress = "1", PortNumber = 0 },
                        new TrackSegment { NodeAddress = "1", PortNumber = 1 }
                    ]
                }
            ]
        });

        // Act
        simulator.Start();
        EnableDccOnNodes(simulator, [1], [4]);

        await WaitUntilAsync(
            () => receivedMessages
                .OfType<FeedbackAddressMessage>()
                .SelectMany(m => m.Addresses.Select(a => a.Address))
                .Distinct()
                .Count() == 10,
            TimeSpan.FromSeconds(5));

        simulator.Stop();

        // Assert: all 10 vehicles (1..10) run, and vehicle 3 stays strictly on its defined track (1:0, 1:1)
        var addressMessages = receivedMessages.OfType<FeedbackAddressMessage>().ToList();
        var observedVehicles = addressMessages
            .SelectMany(m => m.Addresses.Select(a => a.Address))
            .Distinct()
            .OrderBy(a => a)
            .ToList();

        observedVehicles.Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);

        var vehicle3Messages = addressMessages.Where(m => m.Addresses.Any(a => a.Address == 3)).ToList();
        vehicle3Messages.Should().NotBeEmpty();
        vehicle3Messages.Should().OnlyContain(m =>
            m.Address.GetArrayValue() == 1 && (m.FeedbackNumber == 0 || m.FeedbackNumber == 1));
    }

    [TestMethod]
    public async Task Start_ShouldEmitOccupancyOnlyForLoadedTrackPorts_WhenAll10VehicleTracksAreLoaded()
    {
        // Arrange: all 10 vehicles defined strictly on node 1 ports 0..9
        using var simulator = CreateSimulator(out var messageFactory);
        var receivedMessages = new ConcurrentBag<BiDiBInputMessage>();
        simulator.DataReceived = bytes =>
        {
            var msg = messageFactory.CreateInputMessage(bytes);
            if (msg != null)
            {
                receivedMessages.Add(msg);
            }
        };

        simulator.Load(CreateMultiNodeDefinition(node1BmSize: 16, node4BmSize: 16));
        simulator.LoadVehicleTracks(new VehicleTrackConfig
        {
            Vehicles = Enumerable.Range(1, 10).Select(i => new VehicleDefinition
            {
                Address = (ushort)i,
                MinDwellSeconds = 1,
                MaxDwellSeconds = 1,
                Track =
                [
                    new TrackSegment { NodeAddress = "1", PortNumber = i - 1 },
                    new TrackSegment { NodeAddress = "1", PortNumber = i }
                ]
            }).ToArray()
        });

        // Act
        simulator.Start();
        EnableDccOnNodes(simulator, [1], [4]);

        await WaitUntilAsync(
            () => receivedMessages
                .OfType<FeedbackAddressMessage>()
                .SelectMany(m => m.Addresses.Select(a => a.Address))
                .Distinct()
                .Count() == 10,
            TimeSpan.FromSeconds(5));

        simulator.Stop();

        // Assert: non-track node (address 4) receives zero occupancy activity
        var occMessages = receivedMessages.OfType<FeedbackOccupiedMessage>().ToList();
        var freeMessages = receivedMessages.OfType<FeedbackMessage>().Where(m => m.MessageType == BiDiBMessage.MSG_BM_FREE).ToList();
        var addressMessages = receivedMessages.OfType<FeedbackAddressMessage>().ToList();

        occMessages.Should().NotBeEmpty();
        occMessages.Should().NotContain(m => m.Address.GetArrayValue() == 4);
        freeMessages.Should().NotContain(m => m.Address.GetArrayValue() == 4);
        addressMessages.Should().NotContain(m => m.Address.GetArrayValue() == 4);
    }

    [TestMethod]
    public async Task Start_ShouldGenerateAndRunFallbackRoutesForVehicles1To10_WhenNoVehicleTracksAreLoaded()
    {
        // Arrange
        using var simulator = CreateSimulator(out var messageFactory);
        var receivedMessages = new ConcurrentBag<BiDiBInputMessage>();
        simulator.DataReceived = bytes =>
        {
            var msg = messageFactory.CreateInputMessage(bytes);
            if (msg != null)
            {
                receivedMessages.Add(msg);
            }
        };

        simulator.Load(CreateMultiNodeDefinition(node1BmSize: 16, node4BmSize: 8));

        // Act
        simulator.Start();
        EnableDccOnNodes(simulator, [1], [4]);

        await WaitUntilAsync(
            () => receivedMessages
                .OfType<FeedbackAddressMessage>()
                .SelectMany(m => m.Addresses.Select(a => a.Address))
                .Distinct()
                .Count() == 10,
            TimeSpan.FromSeconds(5));

        simulator.Stop();

        // Assert
        var occMessages = receivedMessages.OfType<FeedbackOccupiedMessage>().ToList();
        var observedVehicles = receivedMessages
            .OfType<FeedbackAddressMessage>()
            .SelectMany(m => m.Addresses.Select(a => a.Address))
            .Distinct()
            .OrderBy(a => a)
            .ToList();

        occMessages.Should().NotBeEmpty();
        occMessages.Should().OnlyContain(m =>
            (m.Address.GetArrayValue() == 1 && m.FeedbackNumber < 16)
            || (m.Address.GetArrayValue() == 4 && m.FeedbackNumber < 8));
        observedVehicles.Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
    }

    [TestMethod]
    public async Task Start_ShouldRegenerateFallbackRoutesOnRestart_WhenNoVehicleTracksAreLoaded()
    {
        // Arrange
        using var simulator = CreateSimulator(out var messageFactory);
        simulator.Load(CreateMultiNodeDefinition(node1BmSize: 16, node4BmSize: 8));

        async Task<Dictionary<ushort, (int NodeAddress, int Port)>> RunOnceAsync()
        {
            var firstPortByVehicle = new ConcurrentDictionary<ushort, (int NodeAddress, int Port)>();
            simulator.DataReceived = bytes =>
            {
                if (messageFactory.CreateInputMessage(bytes) is FeedbackAddressMessage msg)
                {
                    foreach (var decoder in msg.Addresses)
                    {
                        firstPortByVehicle.TryAdd(decoder.Address, (msg.Address.GetArrayValue(), msg.FeedbackNumber));
                    }
                }
            };

            simulator.Start();
            EnableDccOnNodes(simulator, [1], [4]);

            await WaitUntilAsync(() => firstPortByVehicle.Count == 10, TimeSpan.FromSeconds(5));

            simulator.Stop();
            return firstPortByVehicle.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }

        // Act
        var firstRun = await RunOnceAsync();
        var secondRun = await RunOnceAsync();

        // Assert
        firstRun.Keys.OrderBy(k => k).Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        secondRun.Keys.OrderBy(k => k).Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        secondRun.Should().NotEqual(firstRun);
    }
}
