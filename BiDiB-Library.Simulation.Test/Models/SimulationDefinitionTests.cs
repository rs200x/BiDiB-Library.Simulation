using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using org.bidib.Net.Core.Services;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Models;

[TestClass]
[TestCategory(TestCategory.UnitTest)]
[DeploymentItem(SimulationXmlFile, TestDataFolder)]
[DeploymentItem(Simulation30XmlFile, TestDataFolder)]
[DeploymentItem(Simulation30Flat3XmlFile, TestDataFolder)]
[DeploymentItem(Simulation30Flat4XmlFile, TestDataFolder)]
[DeploymentItem(Simulation30Flat5XmlFile, TestDataFolder)]
[DeploymentItem(SimulationJsonFile, TestDataFolder)]
public class SimulationDefinitionTests : TestClass
{
    private const string TestDataFolder = "TestData/";
    private const string SimulationXmlFile =  TestDataFolder + "simulation.xml";
    private const string Simulation30XmlFile =  TestDataFolder + "simulation_3_0.xml";

    private const string Simulation30Flat3XmlFile = TestDataFolder + "simv3-flat3.xml";
    private const string Simulation30Flat4XmlFile = TestDataFolder + "simv3-flat4.xml";
    private const string Simulation30Flat5XmlFile = TestDataFolder + "simv3-flat5.xml";

    private const string SimulationJsonFile = TestDataFolder + "simulation.json";
    
    [TestMethod]
    public void SimulationDefinition_ShouldBeDeserializable_FromXml()
    {
        // Arrange
        var xmlService = new XmlService(Mock.Of<IIoService>(), NullLoggerFactory.Instance);

        // Act
        var definition = xmlService.LoadFromFile<SimulationDefinition>(SimulationXmlFile);

        // Assert
        Validate(definition);
    }
    
    [TestMethod]
    public void SimulationDefinition_ShouldBeDeserializable_From30Xml()
    {
        // Arrange
        var xmlService = new XmlService(Mock.Of<IIoService>(), NullLoggerFactory.Instance);

        // Act
        var definition = xmlService.LoadFromFile<SimulationDefinition3>(Simulation30XmlFile);

        // Assert
        definition.Should().NotBeNull();

        definition.BidibNode.Should().NotBeNull();
        definition.BidibNode.SubNodes.Should().HaveCount(3);
        
        var jsonService = new JsonService(NullLoggerFactory.Instance);
        var jsonFilePath = Simulation30XmlFile.Replace(".xml", ".json");
        var result  = jsonService.SaveToFile(definition, jsonFilePath);
        result.Should().BeTrue();
        
        var jsonDefinition = jsonService.LoadFromFile<SimulationDefinition3>(jsonFilePath);
        jsonDefinition.Should().NotBeNull();
        jsonDefinition.Should().BeEquivalentTo(definition);
        //Validate(definition);
    }

    [TestMethod]
    public void SimulationDefinition_ShouldBeDeserializable_FromFlat3Xml()
    {
        // Arrange
        var xmlService = new XmlService(Mock.Of<IIoService>(), NullLoggerFactory.Instance);

        // Act
        var definition = xmlService.LoadFromFile<SimulationDefinition3>(Simulation30Flat3XmlFile);

        // Assert
        definition.Should().NotBeNull();

        definition.BidibNode.Should().NotBeNull();
        definition.BidibNode.SubNodes.Should().HaveCount(3);

        var jsonService = new JsonService(NullLoggerFactory.Instance);
        var jsonFilePath = Simulation30Flat3XmlFile.Replace(".xml", ".json");
        var result = jsonService.SaveToFile(definition, jsonFilePath);
        result.Should().BeTrue();

        var jsonDefinition = jsonService.LoadFromFile<SimulationDefinition3>(jsonFilePath);
        jsonDefinition.Should().NotBeNull();
        jsonDefinition.Should().BeEquivalentTo(definition);
        //Validate(definition);
    }

    [TestMethod]
    public void SimulationDefinition_ShouldBeDeserializable_FromFlat5Xml()
    {
        // Arrange
        var xmlService = new XmlService(Mock.Of<IIoService>(), NullLoggerFactory.Instance);

        // Act
        var definition = xmlService.LoadFromFile<SimulationDefinition3>(Simulation30Flat5XmlFile);

        // Assert
        definition.Should().NotBeNull();

        definition.BidibNode.Should().NotBeNull();
        definition.BidibNode.SubNodes.Should().HaveCount(3);

        var jsonService = new JsonService(NullLoggerFactory.Instance);
        var jsonFilePath = Simulation30Flat5XmlFile.Replace(".xml", ".json");
        var result = jsonService.SaveToFile(definition, jsonFilePath);
        result.Should().BeTrue();

        var jsonDefinition = jsonService.LoadFromFile<SimulationDefinition3>(jsonFilePath);
        jsonDefinition.Should().NotBeNull();
        jsonDefinition.Should().BeEquivalentTo(definition);
        //Validate(definition);
    }

    [TestMethod]
    public void SimulationDefinition_ShouldBeDeserializable_FromJson()
    {
        // Arrange
        var jsonService = new JsonService(NullLoggerFactory.Instance);

        // Act
        var definition = jsonService.LoadFromFile<SimulationDefinition>(SimulationJsonFile);

        // Assert
        Validate(definition);
    }

    private static void Validate(SimulationDefinition definition)
    {
        Assert.IsNotNull(definition);

        var master = definition.Master;
        Assert.IsNotNull(master);

        master.Address.Should().Be("0");
        master.ClassName.Should().Be("org.bidib.wizard.simulation.GBMboostMasterSimulator");
        master.UserName.Should().Be("Master");
        master.UniqueIdString.Should().Be("DA000D6800FFFF");
        master.ProtocolVersion.Should().Be("0.7");
        master.SoftwareVersion.Should().Be("2.07.00");

        master.Nodes.Should().HaveCount(2);

        var node1 = master.Nodes[0] as Hub;
        Assert.IsNotNull(node1);
        node1.Address.Should().Be("2");
        node1.AutoAddFeature.Should().BeTrue();
        node1.ClassName.Should().Be("org.bidib.jbidibc.simulation.nodes.DefaultNodeSimulator");
        node1.SoftwareVersion.Should().Be("2.0.7");
        var cvs = node1.CVs;
        cvs.Should().HaveCount(2);
        cvs[0].Number.Should().Be("437");
        cvs[0].Value.Should().Be("8");
        cvs[1].Number.Should().Be("440");
        cvs[1].Value.Should().Be("9");
        node1.Features.Should().HaveCount(1);
        node1.Features[0].Type.Should().Be("FEATURE_CTRL_PORT_FLAT_MODEL");
        node1.Features[0].Value.Should().Be(40);

        node1.Nodes.Should().HaveCount(1);
        var sub = node1.Nodes[0];
        sub.Address.Should().Be("4");
        sub.UniqueIdString.Should().Be("4000FFA1FFF001");
        sub.UserName.Should().Be("ChildNode");
        sub.Features.Should().HaveCount(2);
        sub.Features[0].Type.Should().Be("FEATURE_CTRL_MAC_START_MAN");
        sub.Features[0].Value.Should().Be(10);
        sub.Features[1].Type.Should().Be("FEATURE_CTRL_MAC_START_DCC");
        sub.Features[1].Value.Should().Be(20);

        var node2 = master.Nodes[1];
        var backlight = node2.BacklightPorts;
        backlight.Count.Should().Be(6);
        backlight.Offset.Should().Be(20);
        backlight.Ports.Should().HaveCount(2);
        backlight.Ports[0].PortId.Should().Be(0);
        backlight.Ports[0].DimSlopeUp.Should().Be(3);
        backlight.Ports[0].DimSlopeDown.Should().Be(6);
        backlight.Ports[0].DmxMapping.Should().Be(0);
        backlight.Ports[1].PortId.Should().Be(1);
        backlight.Ports[1].DimSlopeUp.Should().Be(5);
        backlight.Ports[1].DimSlopeDown.Should().Be(8);
        backlight.Ports[1].DmxMapping.Should().Be(2);

        var lightPort = node2.LightPorts;
        lightPort.Count.Should().Be(4);
        lightPort.Ports.Should().HaveCount(2);
        lightPort.Ports[0].PortId.Should().Be(2);
        lightPort.Ports[0].DimSlopeUp.Should().Be(3);
        lightPort.Ports[0].DimSlopeDown.Should().Be(6);
        lightPort.Ports[0].DmxMapping.Should().Be(0);
        lightPort.Ports[0].IntensityOff.Should().Be(20);
        lightPort.Ports[0].IntensityOn.Should().Be(240);
        lightPort.Ports[0].RgbValue.Should().Be("FF0000");
        lightPort.Ports[1].PortId.Should().Be(3);
        lightPort.Ports[1].DimSlopeUp.Should().Be(5);
        lightPort.Ports[1].DimSlopeDown.Should().Be(8);
        lightPort.Ports[1].DmxMapping.Should().Be(2);
        lightPort.Ports[1].IntensityOff.Should().Be(23);
        lightPort.Ports[1].IntensityOn.Should().Be(243);
        lightPort.Ports[1].TransitionTime.Should().Be(30);

        node2.SwitchPorts.Count.Should().Be(3);
        node2.InputPorts.Count.Should().Be(4);
        node2.ServoPorts.Count.Should().Be(5);
        node2.SoundPorts.Count.Should().Be(6);
        node2.MotorPorts.Count.Should().Be(7);

        var dmx = node2.DmxChannels;
        dmx.Count.Should().Be(8);
        dmx.Channels.Should().HaveCount(2);
        dmx.Channels[0].ChannelId.Should().Be(1);
        dmx.Channels[0].InitialState.Should().Be(3);
        dmx.Channels[1].ChannelId.Should().Be(2);
        dmx.Channels[1].InitialState.Should().Be(50);
    }
}