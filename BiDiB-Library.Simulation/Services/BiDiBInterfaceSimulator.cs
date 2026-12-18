using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models.BiDiB.Extensions;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.Nodes;
using org.bidib.Net.Simulation.Models.VehicleData;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

public sealed class BiDiBInterfaceSimulator : IBiDiBInterfaceSimulator
{
    private readonly BlockingCollection<byte[]> outputMessageQueue;
    private readonly BlockingCollection<byte[]> inputMessageQueue;
    private bool isActive;
    private readonly IBiDiBMessageExtractor messageExtractor;
    private readonly ISimulationNodeFactory simulationNodeFactory;
    private readonly bool useMessageSecurity;
    private readonly Dictionary<int, SimulationNode> nodes;
    private readonly List<VehicleTrackRunner> vehicleRunners = [];
    private readonly ILogger logger;
    private VehicleTrackConfig loadedVehicleTracks;

    public ISignalQualitySimulator SignalQualitySimulator { get; } = new SignalQualitySimulator();


    public BiDiBInterfaceSimulator(
        IBiDiBMessageExtractor messageExtractor,
        ISimulationNodeFactory simulationNodeFactory)
        : this(messageExtractor, simulationNodeFactory, true, null)
    {
    }

    public BiDiBInterfaceSimulator(
        IBiDiBMessageExtractor messageExtractor,
        ISimulationNodeFactory simulationNodeFactory,
        ILoggerFactory loggerFactory)
        : this(messageExtractor, simulationNodeFactory, true, loggerFactory)
    {
    }

    public BiDiBInterfaceSimulator(
        IBiDiBMessageExtractor messageExtractor,
        ISimulationNodeFactory simulationNodeFactory,
        bool useMessageSecurity)
        : this(messageExtractor, simulationNodeFactory, useMessageSecurity, null)
    {
    }

    public BiDiBInterfaceSimulator(
        IBiDiBMessageExtractor messageExtractor,
        ISimulationNodeFactory simulationNodeFactory,
        bool useMessageSecurity,
        ILoggerFactory loggerFactory)
    {
        this.messageExtractor = messageExtractor;
        this.simulationNodeFactory = simulationNodeFactory;
        this.useMessageSecurity = useMessageSecurity;
        logger = loggerFactory?.CreateLogger<BiDiBInterfaceSimulator>() ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<BiDiBInterfaceSimulator>.Instance;

        inputMessageQueue = new BlockingCollection<byte[]>();
        outputMessageQueue = new BlockingCollection<byte[]>();
        nodes = new Dictionary<int, SimulationNode>();
    }

    public void Load(SimulationDefinition3 simulationDefinition)
    {
        if (simulationDefinition == null)
        {
            throw new ArgumentNullException(nameof(simulationDefinition));
        }

        if (simulationDefinition.BidibNode == null)
        {
            throw new ArgumentException(@"SimulationDefinition3 contains no nodes.", nameof(simulationDefinition));
        }

        var masterNode = simulationDefinition.BidibNode;
        var master = simulationNodeFactory.Create(masterNode, EnqueueResponse);
        AttachSignalQuality(master, masterNode);
        nodes.Add(master.GetAddress(), master);
        AddSubNodes(master, masterNode.SubNodes ?? []);
    }

    public void LoadVehicleData(VehicleDataConfig vehicleDataConfig)
    {
        if (vehicleDataConfig == null)
        {
            return;
        }

        SignalQualitySimulator.LoadVehicleData(vehicleDataConfig);

        foreach (var node in nodes.Values.OfType<GbmBoostMaster>())
        {
            node.ApplyVehicleData(vehicleDataConfig);
        }

        logger.LogInformation("Loaded vehicle data for {Count} vehicle(s)", vehicleDataConfig.Vehicles?.Length ?? 0);
    }

    private void AttachSignalQuality(SimulationNode node, BidibSimulationNode definition)
    {
        node.SignalQualitySimulator = SignalQualitySimulator;
        if (definition?.FeedbackPortSignalQualities is not { Count: > 0 })
        {
            return;
        }

        var nodeAddress = string.Join('.', node.Address ?? [0]);
        foreach (var (portNumber, quality) in definition.FeedbackPortSignalQualities)
        {
            SignalQualitySimulator.ConfigurePortStartQuality(nodeAddress, portNumber, quality);
        }
    }

    public void LoadVehicleTracks(VehicleTrackConfig vehicleTrackConfig)
    {
        if (vehicleTrackConfig?.Vehicles == null) { return; }

        loadedVehicleTracks = vehicleTrackConfig;
        logger.LogInformation("Loaded {Count} vehicle track(s)", vehicleTrackConfig.Vehicles.Length);
    }

    private void AddVehicleRunners(VehicleTrackConfig vehicleTrackConfig)
    {
        if (vehicleTrackConfig?.Vehicles == null) { return; }

        foreach (var vehicle in vehicleTrackConfig.Vehicles)
        {
            if (vehicle.Track == null || vehicle.Track.Length == 0) { continue; }

            RegisterVehiclePorts(vehicle);

            var runner = new VehicleTrackRunner(vehicle, ResolveNode, logger);
            vehicleRunners.Add(runner);
        }
    }

    private void ClearVehicleRunners()
    {
        foreach (var runner in vehicleRunners)
        {
            runner.Dispose();
        }

        vehicleRunners.Clear();
    }

    private void RegisterVehiclePorts(VehicleDefinition vehicle)
    {
        foreach (var segment in vehicle.Track)
        {
            var key = ParseNodeAddress(segment.NodeAddress);
            if (nodes.TryGetValue(key, out var node))
            {
                node.RegisterVehiclePort(segment.PortNumber);
            }
        }
    }

    private SimulationNode ResolveNode(int nodeKey)
    {
        nodes.TryGetValue(nodeKey, out var node);
        return node;
    }

    private static int ParseNodeAddress(string nodeAddress)
    {
        return nodeAddress.Split('.').Select(byte.Parse).ToArray().GetArrayValue();
    }

    private void AddSubNodes(SimulationNode parent, BidibSimulationNode[] subNodes)
    {
        foreach (var subNode in subNodes)
        {
            var node = simulationNodeFactory.Create(subNode, EnqueueResponse);
            if (parent.GetAddress() != 0)
            {
                var extendedAddress = new byte[parent.Address.Length + 1];
                Array.Copy(parent.Address, 0, extendedAddress, 0, parent.Address.Length);
                extendedAddress[parent.Address.Length] = node.Address[0];
                node.Address = extendedAddress;
            }
            AttachSignalQuality(node, subNode);
            nodes.Add(node.GetAddress(), node);
            parent.Children.Add(node);

            var grandChildren = subNode.SubNodes;
            if (grandChildren is { Length: > 0 })
            {
                AddSubNodes(node, grandChildren);
            }
        }
    }

    public void Start()
    {
        isActive = true;
        Task.Factory.StartNew(ProcessInputQueue, TaskCreationOptions.LongRunning);
        Task.Factory.StartNew(ProcessOutputQueue, TaskCreationOptions.LongRunning);

        ClearVehicleRunners();
        AddVehicleRunners(loadedVehicleTracks);

        var definedAddresses = loadedVehicleTracks?.Vehicles?
            .Where(v => v?.Track is { Length: > 0 })
            .Select(v => v.Address)
            .Distinct()
            .ToList() ?? [];

        var fallbackTracks = FallbackVehicleTrackGenerator.GenerateMissing(
            nodes.Values,
            definedAddresses,
            FallbackVehicleTrackGenerator.DefaultVehicleCount);
        if (fallbackTracks.Vehicles.Length > 0)
        {
            AddVehicleRunners(fallbackTracks);
            logger.LogInformation("Generated {Count} fallback vehicle track(s)", fallbackTracks.Vehicles.Length);
        }

        foreach (var simulationNode in nodes.Values)
        {
            simulationNode.Start();
        }

        foreach (var runner in vehicleRunners)
        {
            runner.Start();
        }
    }

    private void ProcessInputQueue()
    {
        while (isActive)
        {
            if (!inputMessageQueue.TryTake(out var message, 100))
            {
                continue;
            }

            DataReceived?.Invoke(message);
        }
    }

    private void ProcessOutputQueue()
    {
        while (isActive)
        {
            if (!outputMessageQueue.TryTake(out var message, 100))
            {
                continue;
            }

            ProcessOutputMessage(message);
        }
    }

    public void Stop()
    {
        foreach (var runner in vehicleRunners)
        {
            runner.Stop();
        }

        isActive = false;
        foreach (var simulationNode in nodes.Values)
        {
            simulationNode.Stop();
        }
        ClearQueue(inputMessageQueue);
        ClearQueue(outputMessageQueue);
    }

    private static void ClearQueue(BlockingCollection<byte[]> queue)
    {
        while (queue.Count > 0)
        {
            queue.TryTake(out var _, 10);
        }
    }

    public void ProcessMessage(byte[] messageBytes)
    {
        if(messageBytes == null)
        {
            throw new ArgumentNullException(nameof(messageBytes));
        }

        outputMessageQueue.Add(messageBytes);
    }

    private void ProcessOutputMessage(byte[] message)
    {
        var messages = messageExtractor.ExtractMessage(message, useMessageSecurity);

        foreach (var inputMessage in messages)
        {
            if (!nodes.ContainsKey(inputMessage.Address.GetArrayValue()))
            {
                continue;
            }

            var node = nodes[inputMessage.Address.GetArrayValue()];
            node.HandleMessage(inputMessage);
        }
    }

    private void EnqueueResponse(byte[] responseBytes)
    {
        inputMessageQueue.Add(responseBytes);
    }

    public Action<byte[]> DataReceived { get; set; }

    public void Dispose()
    {
        foreach (var runner in vehicleRunners)
        {
            runner.Dispose();
        }

        outputMessageQueue?.Dispose();
        inputMessageQueue?.Dispose();
    }
}