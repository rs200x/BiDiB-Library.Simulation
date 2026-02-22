using FluentAssertions;
using Moq;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Services;
using org.bidib.Net.Testing;
using Node = org.bidib.Net.Simulation.Models.Definition.Node;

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
        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), It.IsAny<string>()), Times.Never);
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
        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), It.IsAny<string>()), Times.Never);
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

        SimulationDefinition? definition = null!;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), filePath), Times.Once);
        definition.Should().NotBeNull();
        definition!.Master.Should().NotBeNull();
        definition.Master.Nodes.Should().HaveCount(2);
        definition.Master.Nodes.Should().AllBeOfType<Node>();
        definition.Master.Nodes.ElementAt(0).Address.Should().Be("1");
        definition.Master.Nodes.ElementAt(1).Address.Should().Be("2");
    }

    [TestMethod]
    public void Export_ShouldMapNodeProperties_Correctly()
    {
        // Arrange
        var uniqueIdBytes = new byte[] { 0x12, 0x34, 0x56, 0x78, 0x9A, 0xBC, 0xDE, 0xF0 };
        var features = new List<Feature>
        {
            new() { FeatureId = (byte)BiDiBFeature.FEATURE_BST_VOLT_ADJUSTABLE, Value = 123 },
            new() { FeatureId = (byte)BiDiBFeature.FEATURE_BST_CURMEAS_INTERVAL, Value = 1 }
        };

        var node0 = new BiDiBNode
        {
            Address = [0],
            UserName = "Master Node",
            SoftwareVersion = [1, 2, 3],
            ProtocolVersion = [0, 8],
            Features = features.ToArray(),
            UniqueIdBytes = uniqueIdBytes
        };
        var nodes = new List<BiDiBNode> { node0 };
        var filePath = "props.json";

        SimulationDefinition? definition = null!;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        definition.Should().NotBeNull();
        var master = definition!.Master;
        master.Should().NotBeNull();
        master.Address.Should().Be("0");
        master.UserName.Should().Be("Master Node");
        master.SoftwareVersion.Should().Be("1.02.03");
        master.ProtocolVersion.Should().Be("0.8");
        master.UniqueIdString.Should().Be("123456789ABCDEF0");
        master.Features.Should().HaveCount(2);
        master.Features.ElementAt(0).Type.Should().Be("FEATURE_BST_VOLT_ADJUSTABLE");
        master.Features.ElementAt(0).Value.Should().Be(123);
        master.Features.ElementAt(1).Type.Should().Be("FEATURE_BST_CURMEAS_INTERVAL");
        master.Features.ElementAt(1).Value.Should().Be(1);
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

        SimulationDefinition? definition = null!;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        definition.Should().NotBeNull();
        definition!.Master.Nodes.Should().HaveCount(1);

        var level1Hub = definition.Master.Nodes.ElementAt(0).Should().BeOfType<Hub>().Subject;
        level1Hub.Address.Should().Be("1");
        level1Hub.Nodes.Should().HaveCount(1);

        var level2Hub = level1Hub.Nodes.ElementAt(0).Should().BeOfType<Hub>().Subject;
        level2Hub.Address.Should().Be("1");
        level2Hub.Nodes.Should().HaveCount(1);

        var level3Hub = level2Hub.Nodes.ElementAt(0).Should().BeOfType<Hub>().Subject;
        level3Hub.Address.Should().Be("1");
        level3Hub.Nodes.Should().HaveCount(1);

        var level4Hub = level3Hub.Nodes.ElementAt(0).Should().BeOfType<Hub>().Subject;
        level4Hub.Address.Should().Be("1");
        level4Hub.Nodes.Should().HaveCount(1);

        var level5Node = level4Hub.Nodes.ElementAt(0).Should().BeOfType<Node>().Subject;
        level5Node.Address.Should().Be("1");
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

        SimulationDefinition? definition = null!;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        definition.Should().NotBeNull();
        definition!.Master.Nodes.Should().HaveCount(5);
        definition.Master.Nodes.Should().AllBeOfType<Node>();

        for (int i = 0; i < 5; i++)
        {
            definition.Master.Nodes.ElementAt(i).Address.Should().Be((i + 1).ToString());
            definition.Master.Nodes.ElementAt(i).UserName.Should().Be($"N{i + 1}");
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

        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), It.IsAny<string>())).Returns(false);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), filePath), Times.Once);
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

        SimulationDefinition? definition = null!;
        jsonService.Setup(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), It.IsAny<string>()))
            .Callback<object, string>((d, _) => definition = d as SimulationDefinition).Returns(true);

        // Act
        Target.Export(nodes, filePath);

        // Assert
        definition.Should().NotBeNull();
        definition!.Master.Nodes.Should().HaveCount(2);

        // First child should be a Hub
        var hub1 = definition.Master.Nodes.ElementAt(0).Should().BeOfType<Hub>().Subject;
        hub1.Address.Should().Be("1");
        hub1.Nodes.Should().HaveCount(3);

        // Hub1's children: Leaf, SubHub, Leaf
        hub1.Nodes.ElementAt(0).Should().BeOfType<Node>().Which.Address.Should().Be("1");
        hub1.Nodes.ElementAt(1).Should().BeOfType<Hub>().Which.Address.Should().Be("2");
        hub1.Nodes.ElementAt(2).Should().BeOfType<Node>().Which.Address.Should().Be("3");

        // SubHub should have one child
        var subHub = (Hub)hub1.Nodes.ElementAt(1);
        subHub.Nodes.Should().HaveCount(1);
        subHub.Nodes.ElementAt(0).Should().BeOfType<Node>().Which.Address.Should().Be("1");

        // Second child should be a simple Node
        definition.Master.Nodes.ElementAt(1).Should().BeOfType<Node>().Which.Address.Should().Be("2");

        jsonService.Verify(x => x.SaveToFile(It.IsAny<SimulationDefinition>(), filePath), Times.Once);
    }
}