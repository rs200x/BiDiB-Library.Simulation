using System.IO;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Services;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Services;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Services;

[TestClass]
[TestCategory(TestCategory.UnitTest)]
public class SimulationExportServiceTests : TestClass<SimulationExportService>
{
    private Mock<IJsonService> jsonService = null!;

    protected override void OnTestInitialize()
    {
        base.OnTestInitialize();

        jsonService = new Mock<IJsonService>();

        Target = new SimulationExportService(jsonService.Object);
    }

    [TestMethod]
    public void Export_ShouldAbort_WhenNoRootNodeExists()
    {
        // Arrange
        var node1 = new BiDiBNode
        {
            Address = [1], UserName = "N_1", SoftwareVersion = [0], ProtocolVersion = [0], Features = []
        };
        var node2 = new BiDiBNode
        {
            Address = [2], UserName = "N_2", SoftwareVersion = [0], ProtocolVersion = [0], Features = []
        };
        var nodes = new List<BiDiBNode> { node1, node2 };
        var filePath = "sim.json";

        // Act
        Target.Export(nodes, filePath);

        // Assert
        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public void Export_ShouldHandleEmptyNodeCollection()
    {
        // Arrange
        var nodes = new List<BiDiBNode>();
        var filePath = "sim.json";

        // Act
        Target.Export(nodes, filePath);

        // Assert
        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public void Export_ShouldCreateSimpleHierarchy_WithOnlyRootAndDirectChildren()
    {
        // Arrange
        var node0 = new BiDiBNode
        {
            Address = [0], UserName = "Root", SoftwareVersion = [1, 2], ProtocolVersion = [2, 1], Features = []
        };
        var node1 = new BiDiBNode
        {
            Address = [1], UserName = "Node1", SoftwareVersion = [1, 0], ProtocolVersion = [1, 5], Features = []
        };
        var node2 = new BiDiBNode
        {
            Address = [2], UserName = "Node2", SoftwareVersion = [2, 1], ProtocolVersion = [1, 6], Features = []
        };
        var nodes = new List<BiDiBNode> { node0, node1, node2 };
        var filePath = "test.json";

        SimulationDefinition3? definition = null;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition3).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), filePath), Times.Once);
        definition.Should().NotBeNull();
        definition!.BidibNode.Should().NotBeNull();
        definition.BidibNode.SubNodes.Should().HaveCount(2);
        definition.BidibNode.SubNodes[0].Address.Should().Be("1");
        definition.BidibNode.SubNodes[1].Address.Should().Be("2");
    }

    [TestMethod]
    public void Export_ShouldMapNodeProperties_Correctly()
    {
        // Arrange
        var uniqueIdBytes = new byte[] { 0x12, 0x34, 0x56, 0x78, 0x9A, 0xBC, 0xDE };
        var features = new List<Feature>
        {
            new() { FeatureId = (byte)BiDiBFeature.FEATURE_BST_VOLT_ADJUSTABLE, Value = 123 },
            new() { FeatureId = (byte)BiDiBFeature.FEATURE_BST_CURMEAS_INTERVAL, Value = 1 }
        };

        var node0 = new BiDiBNode
        {
            Address = [0],
            ProductName = "GBMBoost Master",
            UserName = "Master Node",
            SoftwareVersion = [1, 2, 3],
            ProtocolVersion = [0, 8],
            Features = features.ToArray(),
            FeedbackPorts = [new FeedbackPort { Number = 0, Name = "Track 0" }],
            UniqueIdBytes = uniqueIdBytes
        };
        var nodes = new List<BiDiBNode> { node0 };
        var filePath = "props.json";

        SimulationDefinition3? definition = null;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition3).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        definition.Should().NotBeNull();
        var master = definition!.BidibNode;
        master.Should().NotBeNull();
        master.Address.Should().Be("0");
        master.ProductName.Should().Be("GBMBoost Master");
        master.UserName.Should().Be("Master Node");
        master.FirmwareRelease.Should().Be("1.02.03");
        master.Protocol.Should().Be("0.8");
        master.UniqueId.Should().Be(node0.UniqueId);
        master.Features.Should().HaveCount(2);
        master.Features[0].FeatureId.Should().Be((byte)BiDiBFeature.FEATURE_BST_VOLT_ADJUSTABLE);
        master.Features[0].Name.Should().Be("FEATURE_BST_VOLT_ADJUSTABLE");
        master.Features[0].Value.Should().Be(123);
        master.Features[1].FeatureId.Should().Be((byte)BiDiBFeature.FEATURE_BST_CURMEAS_INTERVAL);
        master.Features[1].Name.Should().Be("FEATURE_BST_CURMEAS_INTERVAL");
        master.Features[1].Value.Should().Be(1);
        master.FeedbackPorts.Should().ContainSingle(p => p.Number == 0 && p.Name == "Track 0");
        master.SubNodes.Should().BeNull();
    }

    [TestMethod]
    public void Export_ShouldHandleDeepHierarchy_WithMultipleLevels()
    {
        // Arrange
        var node0 = new BiDiBNode
            { Address = [0], UserName = "Root", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node1 = new BiDiBNode
        {
            Address = [1], UserName = "N1", SoftwareVersion = [0], ProtocolVersion = [0], Features = [],
            UniqueId = BitConverter.ToInt64([1, 0, 0, 0, 0, 0, 128, 0], 0)
        };
        var node2 = new BiDiBNode
        {
            Address = [1, 1], UserName = "N1_1", SoftwareVersion = [0], ProtocolVersion = [0], Features = [],
            UniqueId = BitConverter.ToInt64([2, 0, 0, 0, 0, 0, 128, 0], 0)
        };
        var node3 = new BiDiBNode
        {
            Address = [1, 1, 1], UserName = "N1_1_1", SoftwareVersion = [0], ProtocolVersion = [0], Features = [],
            UniqueId = BitConverter.ToInt64([3, 0, 0, 0, 0, 0, 128, 0], 0)
        };
        var node4 = new BiDiBNode
        {
            Address = [1, 1, 1, 1], UserName = "N1_1_1_1", SoftwareVersion = [0], ProtocolVersion = [0], Features = [],
            UniqueId = BitConverter.ToInt64([4, 0, 0, 0, 0, 0, 128, 0], 0)
        };
        var node5 = new BiDiBNode
        {
            Address = [1, 1, 1, 1, 1], UserName = "N1_1_1_1_1", SoftwareVersion = [0], ProtocolVersion = [0],
            Features = []
        };

        var nodes = new List<BiDiBNode> { node0, node1, node2, node3, node4, node5 };
        var filePath = "deep.json";

        SimulationDefinition3? definition = null;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition3).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        definition.Should().NotBeNull();
        definition!.BidibNode.SubNodes.Should().HaveCount(1);

        var level1 = definition.BidibNode.SubNodes[0];
        level1.Address.Should().Be("1");
        level1.SubNodes.Should().HaveCount(1);

        var level2 = level1.SubNodes[0];
        level2.Address.Should().Be("1");
        level2.SubNodes.Should().HaveCount(1);

        var level3 = level2.SubNodes[0];
        level3.Address.Should().Be("1");
        level3.SubNodes.Should().HaveCount(1);

        var level4 = level3.SubNodes[0];
        level4.Address.Should().Be("1");
        level4.SubNodes.Should().HaveCount(1);

        var level5 = level4.SubNodes[0];
        level5.Address.Should().Be("1");
        level5.SubNodes.Should().BeNull();
    }

    [TestMethod]
    public void Export_ShouldHandleMultipleSiblings_AtSameLevel()
    {
        // Arrange
        var node0 = new BiDiBNode
            { Address = [0], UserName = "Root", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node1 = new BiDiBNode
            { Address = [1], UserName = "N1", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node2 = new BiDiBNode
            { Address = [2], UserName = "N2", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node3 = new BiDiBNode
            { Address = [3], UserName = "N3", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node4 = new BiDiBNode
            { Address = [4], UserName = "N4", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node5 = new BiDiBNode
            { Address = [5], UserName = "N5", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };

        var nodes = new List<BiDiBNode> { node0, node1, node2, node3, node4, node5 };
        var filePath = "siblings.json";

        SimulationDefinition3? definition = null;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition3).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        definition.Should().NotBeNull();
        definition!.BidibNode.SubNodes.Should().HaveCount(5);

        for (int i = 0; i < 5; i++)
        {
            definition.BidibNode.SubNodes[i].Address.Should().Be((i + 1).ToString());
            definition.BidibNode.SubNodes[i].UserName.Should().Be($"N{i + 1}");
        }
    }

    [TestMethod]
    public void Export_ShouldHandleJsonServiceFailure()
    {
        // Arrange
        var node0 = new BiDiBNode
            { Address = [0], UserName = "Root", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var nodes = new List<BiDiBNode> { node0 };
        var filePath = "fail.json";

        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), It.IsAny<string>())).Returns(false);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), filePath), Times.Once);
    }

    [TestMethod]
    public void Export_ShouldCreateCorrectHubStructure_WithMixedChildren()
    {
        // Arrange
        var node0 = new BiDiBNode
            { Address = [0], UserName = "Root", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node1 = new BiDiBNode
        {
            Address = [1], UserName = "Hub1", SoftwareVersion = [0], ProtocolVersion = [0], Features = [],
            UniqueId = BitConverter.ToInt64([1, 0, 0, 0, 0, 0, 128, 0], 0)
        };
        var node2 = new BiDiBNode
            { Address = [1, 1], UserName = "Leaf1", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node3 = new BiDiBNode
        {
            Address = [1, 2], UserName = "SubHub", SoftwareVersion = [0], ProtocolVersion = [0], Features = [],
            UniqueId = BitConverter.ToInt64([2, 0, 0, 0, 0, 0, 128, 0], 0)
        };
        var node4 = new BiDiBNode
            { Address = [1, 2, 1], UserName = "Leaf2", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node5 = new BiDiBNode
            { Address = [1, 3], UserName = "Leaf3", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };
        var node6 = new BiDiBNode
            { Address = [2], UserName = "Leaf4", SoftwareVersion = [0], ProtocolVersion = [0], Features = [] };

        var nodes = new List<BiDiBNode> { node0, node1, node2, node3, node4, node5, node6 };
        var filePath = "mixed.json";

        SimulationDefinition3? definition = null;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition3).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        definition.Should().NotBeNull();
        definition!.BidibNode.SubNodes.Should().HaveCount(2);

        var hub1 = definition.BidibNode.SubNodes[0];
        hub1.Address.Should().Be("1");
        hub1.SubNodes.Should().HaveCount(3);
        hub1.SubNodes[0].Address.Should().Be("1");
        hub1.SubNodes[1].Address.Should().Be("2");
        hub1.SubNodes[2].Address.Should().Be("3");

        var subHub = hub1.SubNodes[1];
        subHub.SubNodes.Should().HaveCount(1);
        subHub.SubNodes[0].Address.Should().Be("1");

        var leaf4 = definition.BidibNode.SubNodes[1];
        leaf4.Address.Should().Be("2");
        leaf4.SubNodes.Should().BeNull();

        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition3>(), filePath), Times.Once);
    }

    [TestMethod]
    public void Export_ShouldWriteSimulationDefinition3Json_ThatRoundTripsThroughSimulationFileLoader()
    {
        // Arrange
        var tempFile = Path.Combine(Path.GetTempPath(), $"simv3-export-{Guid.NewGuid():N}.json");
        try
        {
            var realJsonService = new JsonService(NullLoggerFactory.Instance);
            var ioService = new IoService(NullLogger<IoService>.Instance);
            var xmlService = new XmlService(ioService, NullLoggerFactory.Instance);
            var exporter = new SimulationExportService(realJsonService);
            var loader = new SimulationFileLoader(ioService, xmlService, realJsonService, NullLogger<SimulationFileLoader>.Instance);

            var nodes = new List<BiDiBNode>
            {
                new()
                {
                    Address = [0],
                    UniqueId = 0x05000D6B000000L,
                    ProductName = "BiDiB-IF2",
                    UserName = "Master",
                    SoftwareVersion = [2, 4, 3],
                    ProtocolVersion = [0, 8],
                    Features = []
                },
                new()
                {
                    Address = [1],
                    UniqueId = 0x05000D01000001L,
                    ProductName = "GBM16TS",
                    UserName = "Station",
                    SoftwareVersion = [1, 0, 0],
                    ProtocolVersion = [0, 7],
                    Features = [new Feature { FeatureId = (byte)BiDiBFeature.FEATURE_BM_SIZE, Value = 16 }],
                    FeedbackPorts = [new FeedbackPort { Number = 0, Name = "Track 0" }]
                }
            };

            // Act
            exporter.Export(nodes, tempFile);
            var rawJson = File.ReadAllText(tempFile);
            var loaded = loader.Load(tempFile);

            // Assert
            rawJson.Should().Contain("\"bidibNode\"", "exported file must use SimulationDefinition3 format, not legacy master format");
            rawJson.Should().NotContain("\"master\"");
            loaded.BidibNode.Address.Should().Be("0");
            loaded.BidibNode.SubNodes.Should().ContainSingle();
            loaded.BidibNode.SubNodes[0].Address.Should().Be("1");
            loaded.BidibNode.SubNodes[0].FeedbackPorts.Should().ContainSingle(p => p.Number == 0 && p.Name == "Track 0");
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }
}