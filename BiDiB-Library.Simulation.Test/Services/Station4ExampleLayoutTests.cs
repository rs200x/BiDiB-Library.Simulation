using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Services;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.Nodes;
using org.bidib.Net.Simulation.Services;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Services;

[TestClass]
[TestCategory(TestCategory.UnitTest)]
public class Station4ExampleLayoutTests : TestClass
{
    private const string Station4SimulationFile = "TestData/simv3-station4.json";

    private static SimulationFileLoader CreateLoader()
    {
        var ioService = new IoService(NullLogger<IoService>.Instance);
        var xmlService = new XmlService(ioService, NullLoggerFactory.Instance);
        var jsonService = new JsonService(NullLoggerFactory.Instance);
        return new SimulationFileLoader(ioService, xmlService, jsonService, NullLogger<SimulationFileLoader>.Instance);
    }

    [TestMethod]
    public void Load_ShouldLoadStation4Topology_WithAllExpectedNodes()
    {
        // Arrange
        var loader = CreateLoader();

        // Act
        var definition = loader.Load(Station4SimulationFile);

        // Assert
        definition.Should().NotBeNull();
        definition.Should().NotBeSameAs(SimulationDefinition3.Sample);
        definition.BidibNode.Address.Should().Be("0");
        definition.BidibNode.ProductName.Should().Be("BiDiB-IF2");
        definition.BidibNode.SubNodes.Should().HaveCount(4);

        var node1 = definition.BidibNode.SubNodes.Single(n => n.Address == "1");
        node1.ProductName.Should().Be("GBMBoost Node");
        node1.Features.Single(f => f.FeatureId == (byte)BiDiBFeature.FEATURE_BM_SIZE).Value.Should().Be(32);
        node1.FeedbackPorts.Should().HaveCount(32);

        var node2 = definition.BidibNode.SubNodes.Single(n => n.Address == "2");
        node2.ProductName.Should().Be("OneControl-08-00-32-20");

        var node3 = definition.BidibNode.SubNodes.Single(n => n.Address == "3");
        node3.ProductName.Should().Be("GBM16TS");
        node3.Features.Single(f => f.FeatureId == (byte)BiDiBFeature.FEATURE_BM_SIZE).Value.Should().Be(16);
        node3.FeedbackPorts.Should().HaveCount(16);

        var node4 = definition.BidibNode.SubNodes.Single(n => n.Address == "4");
        node4.ProductName.Should().Be("Neo_Signal");
    }

    [TestMethod]
    public void LoadVehicleTracks_ShouldResolveAllNodesAndFeedbackPortsWithinBmSize()
    {
        // Arrange
        var loader = CreateLoader();
        var definition = loader.Load(Station4SimulationFile);
        var factory = new SimulationNodeFactory(NullLogger<SimulationNodeFactory>.Instance);
        var simNodes = new Dictionary<int, SimulationNode>();

        void RegisterNode(BidibSimulationNode nodeDef)
        {
            var simNode = factory.Create(nodeDef, _ => { });
            simNodes[simNode.Address.GetArrayValue()] = simNode;
            if (nodeDef.SubNodes == null)
            {
                return;
            }

            foreach (var sub in nodeDef.SubNodes)
            {
                RegisterNode(sub);
            }
        }

        RegisterNode(definition.BidibNode);

        // Act
        var tracks = loader.LoadVehicleTracks(Station4SimulationFile);

        // Assert
        tracks.Should().NotBeNull();
        tracks.Vehicles.Should().NotBeNullOrEmpty();

        var allDefs = new List<BidibSimulationNode> { definition.BidibNode };
        allDefs.AddRange(definition.BidibNode.SubNodes);

        try
        {
            foreach (var vehicle in tracks.Vehicles)
            {
                vehicle.Track.Should().NotBeNullOrEmpty();
                vehicle.MinDwellSeconds.Should().BeGreaterThanOrEqualTo(1);
                vehicle.MaxDwellSeconds.Should().BeGreaterThanOrEqualTo(vehicle.MinDwellSeconds);

                foreach (var segment in vehicle.Track)
                {
                    segment.NodeAddress.Should().BeOneOf("1", "3");

                    var addrValue = segment.NodeAddress.Split('.').Select(byte.Parse).ToArray().GetArrayValue();
                    simNodes.Should().ContainKey(addrValue);
                    var simNode = simNodes[addrValue];
                    simNode.FeedbackPorts.Should().NotBeNull();
                    simNode.FeedbackPorts.Should().Contain(p => p.Number == segment.PortNumber);

                    var nodeDef = allDefs.Single(n => n.Address == segment.NodeAddress);
                    var bmSize = nodeDef.Features.Single(f => f.FeatureId == (byte)BiDiBFeature.FEATURE_BM_SIZE).Value;
                    segment.PortNumber.Should().BeInRange(0, bmSize - 1);
                }
            }
        }
        finally
        {
            foreach (var simNode in simNodes.Values)
            {
                simNode.Stop();
            }
        }
    }

    [TestMethod]
    public void LoadVehicleTracks_ShouldTraverseFourStationTracksFourTurnoutsPerSide_WithAtLeastThreeSectionsBetweenTurnouts()
    {
        // Arrange
        var loader = CreateLoader();

        // Act
        var tracks = loader.LoadVehicleTracks(Station4SimulationFile);

        // Assert
        tracks.Should().NotBeNull();
        var route = tracks.Vehicles[0].Track;
        route.Should().NotBeNullOrEmpty();

        // Build undirected topology graph from consecutive cyclic route steps
        var adjacency = new Dictionary<string, HashSet<string>>();
        for (var i = 0; i < route.Length; i++)
        {
            var current = $"{route[i].NodeAddress}:{route[i].PortNumber}";
            var nextSeg = route[(i + 1) % route.Length];
            var next = $"{nextSeg.NodeAddress}:{nextSeg.PortNumber}";

            current.Should().NotBe(next, "route should not contain consecutive duplicate segments");

            if (!adjacency.TryGetValue(current, out var currentNeighbors))
            {
                currentNeighbors = [];
                adjacency[current] = currentNeighbors;
            }

            if (!adjacency.TryGetValue(next, out var nextNeighbors))
            {
                nextNeighbors = [];
                adjacency[next] = nextNeighbors;
            }

            currentNeighbors.Add(next);
            nextNeighbors.Add(current);
        }

        // All 48 feedback ports (32 on Node 1 + 16 on Node 3) are distinct physical sections
        adjacency.Keys.Should().HaveCount(48);

        // 4 turnouts per side = 8 degree-3 vertices; all other 40 sections have degree 2
        var turnouts = adjacency.Where(kv => kv.Value.Count == 3).Select(kv => kv.Key).ToHashSet();
        turnouts.Should().HaveCount(8);
        adjacency.Where(kv => kv.Value.Count == 2).Should().HaveCount(40);

        // Verify every direct path between any two turnouts has at least 3 intermediate track sections
        var pathCount = 0;
        foreach (var turnout in turnouts)
        {
            foreach (var firstStep in adjacency[turnout])
            {
                var prev = turnout;
                var curr = firstStep;
                var intermediateCount = 0;

                while (!turnouts.Contains(curr))
                {
                    intermediateCount++;
                    var next = adjacency[curr].Single(n => n != prev);
                    prev = curr;
                    curr = next;
                }

                intermediateCount.Should().BeGreaterThanOrEqualTo(
                    3,
                    $"path from {turnout} to {curr} via {firstStep} must contain at least 3 track sections");
                pathCount++;
            }
        }

        // 8 degree-3 turnouts -> 24 directed half-paths -> 12 undirected paths (4 station tracks + 6 ladder paths + 2 loops)
        pathCount.Should().Be(24);
    }
}
