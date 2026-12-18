using FluentAssertions;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Simulation.Models.Nodes;
using org.bidib.Net.Simulation.Services;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Services;

[TestClass]
[TestCategory(TestCategory.UnitTest)]
public class FallbackVehicleTrackGeneratorTests : TestClass
{
    private static SimulationNode CreateNodeWithFeedbackPorts(byte[] address, byte feedbackPortCount)
    {
        var node = new SimulationNode
        {
            Address = address,
            Features = feedbackPortCount > 0
                ? [new Feature { FeatureId = (byte)BiDiBFeature.FEATURE_BM_SIZE, Value = feedbackPortCount }]
                : []
        };
        node.Initialize(_ => { });
        node.Start();
        node.Stop();
        return node;
    }

    [TestMethod]
    public void Generate_ShouldCreateFixedCyclicRoutesForVehicles1To10_WhenFeedbackPortsExist()
    {
        // Arrange
        using var node1 = CreateNodeWithFeedbackPorts([1], 16);
        using var node3 = CreateNodeWithFeedbackPorts([3], 8);
        SimulationNode[] nodes = [node1, node3];

        // Act
        var config = FallbackVehicleTrackGenerator.Generate(nodes, new Random(12345));

        // Assert
        config.Should().NotBeNull();
        config.Vehicles.Should().HaveCount(10);
        config.Vehicles.Select(v => v.Address).Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);

        foreach (var vehicle in config.Vehicles)
        {
            vehicle.Track.Length.Should().BeInRange(6, 12);
            vehicle.MinDwellSeconds.Should().BeGreaterThanOrEqualTo(1);
            vehicle.MaxDwellSeconds.Should().BeGreaterThanOrEqualTo(vehicle.MinDwellSeconds);

            for (var i = 0; i < vehicle.Track.Length; i++)
            {
                var current = vehicle.Track[i];
                var next = vehicle.Track[(i + 1) % vehicle.Track.Length];

                current.NodeAddress.Should().BeOneOf("1", "3");
                if (current.NodeAddress == "1")
                {
                    current.PortNumber.Should().BeInRange(0, 15);
                }
                else
                {
                    current.PortNumber.Should().BeInRange(0, 7);
                }

                $"{current.NodeAddress}:{current.PortNumber}"
                    .Should().NotBe($"{next.NodeAddress}:{next.PortNumber}");
            }
        }
    }

    [TestMethod]
    public void Generate_ShouldBeDeterministic_WhenSameSeededRandomIsProvided()
    {
        // Arrange
        using var node1 = CreateNodeWithFeedbackPorts([1], 16);
        using var node3 = CreateNodeWithFeedbackPorts([3], 16);
        SimulationNode[] nodes = [node1, node3];

        // Act
        var first = FallbackVehicleTrackGenerator.Generate(nodes, new Random(42));
        var second = FallbackVehicleTrackGenerator.Generate(nodes, new Random(42));

        // Assert
        second.Should().BeEquivalentTo(first, options => options.WithStrictOrdering());
    }

    [TestMethod]
    public void Generate_ShouldClampRouteLengthAndAllowOverlaps_WhenFewerPortsThanDesired()
    {
        // Arrange
        using var node1 = CreateNodeWithFeedbackPorts([1], 3);
        SimulationNode[] nodes = [node1];

        // Act
        var config = FallbackVehicleTrackGenerator.Generate(nodes, new Random(99));

        // Assert
        config.Vehicles.Should().HaveCount(10);
        config.Vehicles.Select(v => v.Address).Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);

        foreach (var vehicle in config.Vehicles)
        {
            vehicle.Track.Should().HaveCount(3);
            vehicle.Track.Should().OnlyContain(s => s.NodeAddress == "1" && s.PortNumber >= 0 && s.PortNumber < 3);
            vehicle.Track.Select(s => s.PortNumber).Distinct().Should().HaveCount(3);
        }

        // Overlaps across vehicles must exist since 10 vehicles share 3 ports
        var allPortUsages = config.Vehicles.SelectMany(v => v.Track.Select(s => $"{s.NodeAddress}:{s.PortNumber}")).ToList();
        allPortUsages.Should().HaveCount(30);
        allPortUsages.Distinct().Should().HaveCount(3);
    }

    [TestMethod]
    public void Generate_ShouldReturnEmptyConfig_WhenNoFeedbackPortsExist()
    {
        // Arrange
        using var node0 = CreateNodeWithFeedbackPorts([0], 0);
        using var node2 = CreateNodeWithFeedbackPorts([2], 0);

        // Act
        var config = FallbackVehicleTrackGenerator.Generate([node0, node2], new Random(7));

        // Assert
        config.Should().NotBeNull();
        config.Vehicles.Should().BeEmpty();
    }

    [TestMethod]
    public void GenerateMissing_ShouldFillRemainingVehiclesUpToTargetCount_SkippingExistingAddresses()
    {
        // Arrange
        using var node1 = CreateNodeWithFeedbackPorts([1], 16);

        // Act
        var config = FallbackVehicleTrackGenerator.GenerateMissing([node1], [3, 7], 10, new Random(123));

        // Assert
        config.Vehicles.Should().HaveCount(8);
        config.Vehicles.Select(v => v.Address).Should().Equal(1, 2, 4, 5, 6, 8, 9, 10);
    }

    [TestMethod]
    public void GenerateMissing_ShouldReturnEmpty_WhenTargetCountAlreadyMet()
    {
        // Arrange
        using var node1 = CreateNodeWithFeedbackPorts([1], 16);
        ushort[] existing = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

        // Act
        var config = FallbackVehicleTrackGenerator.GenerateMissing([node1], existing, 10, new Random(123));

        // Assert
        config.Vehicles.Should().BeEmpty();
    }
}
