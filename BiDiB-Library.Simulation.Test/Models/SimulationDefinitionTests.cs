using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Models.Xml;
using org.bidib.Net.Core.Services;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Services;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Models;

[TestClass]
[TestCategory(TestCategory.UnitTest)]
public class SimulationDefinitionTests : TestClass
{
    private const string TestDataFolder = "TestData/";
    private const string SimulationXmlFile = TestDataFolder + "simulation.xml";
    private const string SimulationJsonFile = TestDataFolder + "simulation.json";
    private const string Simulation30Flat3JsonFile = TestDataFolder + "simv3-flat3.json";
    private const string Simulation30Flat4XmlFile = TestDataFolder + "simv3-flat4.xml";
    private const string Simulation30Flat4JsonFile = TestDataFolder + "simv3-flat4.json";
    private const string Simulation30Flat5XmlFile = TestDataFolder + "simv3-flat5.xml";
    private const string Simulation30Lc2XmlFile = TestDataFolder + "sim-export-lc2-20261208.xml";

    private static SimulationFileLoader CreateLoader()
    {
        var ioService = new IoService(NullLogger<IoService>.Instance);
        var xmlService = new XmlService(ioService, NullLoggerFactory.Instance);
        var jsonService = new JsonService(NullLoggerFactory.Instance);
        return new SimulationFileLoader(ioService, xmlService, jsonService, NullLogger<SimulationFileLoader>.Instance);
    }

    [TestMethod]
    public void SimulationDefinition_ShouldBeDeserializable_FromLegacyXml()
    {
        var xmlService = new XmlService(Mock.Of<IIoService>(), NullLoggerFactory.Instance);

        var definition = xmlService.LoadFromFile<SimulationDefinition>(SimulationXmlFile);

        ValidateLegacyXml(definition);
    }

    [TestMethod]
    public void SimulationDefinition_ShouldBeDeserializable_FromLegacyJson()
    {
        var jsonService = new JsonService(NullLoggerFactory.Instance);

        var definition = jsonService.LoadFromFile<SimulationDefinition>(SimulationJsonFile);

        definition.Should().NotBeNull();
        definition.Master.Address.Should().Be("0");
        definition.Master.UniqueIdString.Should().Be("D2000D680064EA");
        definition.Master.UserName.Should().Be("Master");
        definition.Master.Features.Should().HaveCount(1);
        definition.Master.Nodes.Should().HaveCount(2);

        var hub = definition.Master.Nodes[0].Should().BeOfType<Hub>().Subject;
        hub.Address.Should().Be("2");
        hub.AutoAddFeature.Should().BeTrue();
        hub.CVs.Should().HaveCount(2);
        hub.Features.Should().HaveCount(1);

        var multi = definition.Master.Nodes[1];
        multi.Address.Should().Be("4");
        multi.UniqueIdString.Should().Be("05000D82001239");
        multi.BacklightPorts.Count.Should().Be(6);
        multi.LightPorts.Count.Should().Be(4);
        multi.SwitchPorts.Count.Should().Be(3);
        multi.InputPorts.Count.Should().Be(4);
        multi.ServoPorts.Count.Should().Be(5);
        multi.SoundPorts.Count.Should().Be(6);
        multi.MotorPorts.Count.Should().Be(7);
        multi.DmxChannels.Count.Should().Be(8);
    }

    [TestMethod]
    public void SimulationFileLoader_ShouldLoadLegacyXmlIntoV3Model_AndRoundTrip()
    {
        var loader = CreateLoader();

        var definition = loader.Load(SimulationXmlFile);

        definition.Should().NotBeNull();
        definition.Should().NotBeSameAs(SimulationDefinition3.Sample);
        definition.BidibNode.Address.Should().Be("0");
        definition.BidibNode.UserName.Should().Be("Master");
        definition.BidibNode.Protocol.Should().Be("0.7");
        definition.BidibNode.FirmwareRelease.Should().Be("2.07.00");
        definition.BidibNode.Features.Should().HaveCount(2);
        definition.BidibNode.SubNodes.Should().HaveCount(2);

        var hub = definition.BidibNode.SubNodes[0];
        hub.Address.Should().Be("2");
        hub.AutoAddFeature.Should().BeTrue();
        hub.ConfigurationVariables.Should().HaveCount(2);
        hub.Features.Should().HaveCount(1);
        hub.SubNodes.Should().HaveCount(1);
        hub.SubNodes[0].UserName.Should().Be("ChildNode");
        hub.SubNodes[0].Features.Should().HaveCount(2);

        var multi = definition.BidibNode.SubNodes[1];
        multi.Address.Should().Be("4");
        multi.ProductName.Should().Be("MultiDecoder");
        multi.Ports.Should().HaveCount(6 + 4 + 3 + 4 + 5 + 6 + 7);
        multi.Ports.OfType<OutputBacklight>().Should().HaveCount(6);
        multi.Ports.OfType<OutputBacklight>().First(p => p.Number == 1).DmxChannel.Should().Be(2);
        multi.Ports.OfType<OutputLight>().Should().HaveCount(4);
        multi.Ports.OfType<OutputLight>().First(p => p.Number == 2).Rgb.Should().Be(0xFF0000);
        multi.Ports.OfType<OutputLight>().First(p => p.Number == 3).TransitionTime.Should().Be(30);

        AssertRoundTripXmlAndJson(definition);
    }

    [TestMethod]
    public void SimulationFileLoader_ShouldLoadLegacyJsonIntoV3Model_AndRoundTrip()
    {
        var loader = CreateLoader();

        var definition = loader.Load(SimulationJsonFile);

        definition.Should().NotBeNull();
        definition.Should().NotBeSameAs(SimulationDefinition3.Sample);
        definition.BidibNode.Address.Should().Be("0");
        definition.BidibNode.UserName.Should().Be("Master");
        definition.BidibNode.Features.Should().HaveCount(1);
        definition.BidibNode.SubNodes.Should().HaveCount(2);
        definition.BidibNode.SubNodes[0].ConfigurationVariables.Should().HaveCount(2);
        definition.BidibNode.SubNodes[1].Ports.Should().HaveCount(6 + 4 + 3 + 4 + 5 + 6 + 7);

        AssertRoundTripXmlAndJson(definition);
    }

    [TestMethod]
    public void SimulationFileLoader_ShouldLoadFlat3Json_AndRoundTrip()
    {
        var loader = CreateLoader();

        var definition = loader.Load(Simulation30Flat3JsonFile);

        definition.Should().NotBeNull();
        definition.Should().NotBeSameAs(SimulationDefinition3.Sample);
        definition.BidibNode.Address.Should().Be("2");
        definition.BidibNode.UserName.Should().Be("OC_03_BTW 7500B4EB");
        definition.BidibNode.Ports.Should().NotBeEmpty();

        AssertRoundTripXmlAndJson(definition);
    }

    [TestMethod]
    public void SimulationFileLoader_ShouldLoadFlat4XmlAndJsonEquivalently_AndRoundTrip()
    {
        var loader = CreateLoader();

        var xmlDefinition = loader.Load(Simulation30Flat4XmlFile);
        var jsonDefinition = loader.Load(Simulation30Flat4JsonFile);

        xmlDefinition.Should().NotBeNull();
        jsonDefinition.Should().NotBeNull();
        xmlDefinition.BidibNode.SubNodes.Should().HaveCount(4);

        // Verify BiDiB 2.1 macros, macroParameters, macroPoints, accessories, flags, feedbackPorts, ports & configX all loaded from XML
        var oneControl = xmlDefinition.BidibNode.SubNodes[1];
        oneControl.Ports[0].ConfigX.Should().HaveCount(4);
        oneControl.Ports[0].ConfigX.OfType<ConfigX8>().Should().HaveCount(3);
        oneControl.Ports[0].ConfigX.OfType<ConfigX24>().Should().ContainSingle(c => c.ConfigXCodeId == 129 && c.Value == 1026);

        var neoNode = xmlDefinition.BidibNode.SubNodes[3];
        neoNode.Flags.Should().HaveCount(2);
        neoNode.FeedbackPorts.Should().HaveCount(8);
        neoNode.Accessories.Should().NotBeEmpty();
        neoNode.Macros.Should().NotBeEmpty();
        neoNode.Macros[0].MacroParameters.Should().HaveCount(3);
        neoNode.Macros[0].MacroPoints.Should().HaveCount(6);
        neoNode.Features[0].Name.Should().Be("FEATURE_BM_SIZE");

        xmlDefinition.Should().BeEquivalentTo(jsonDefinition);

        AssertRoundTripXmlAndJson(xmlDefinition);
        AssertRoundTripXmlAndJson(jsonDefinition);
    }

    [TestMethod]
    public void SimulationFileLoader_ShouldLoadFlat5Xml_AndRoundTrip()
    {
        var loader = CreateLoader();

        var definition = loader.Load(Simulation30Flat5XmlFile);

        definition.Should().NotBeNull();
        definition.BidibNode.SubNodes.Should().HaveCount(4);

        var neoNode = definition.BidibNode.SubNodes[1];
        neoNode.Macros.Should().NotBeEmpty();
        neoNode.Macros[0].MacroParameters.Should().HaveCount(3);
        neoNode.Macros[0].MacroPoints.Should().HaveCount(6);

        AssertRoundTripXmlAndJson(definition);
    }

    [TestMethod]
    public void SimulationFileLoader_ShouldLoadLc2ExportXml_AndRoundTrip()
    {
        var loader = CreateLoader();

        var definition = loader.Load(Simulation30Lc2XmlFile);

        definition.Should().NotBeNull();
        definition.BidibNode.Address.Should().Be("0");
        definition.BidibNode.SubNodes.Should().HaveCount(1);

        var lc2 = definition.BidibNode.SubNodes[0];
        lc2.ProductName.Should().Be("Lightcontrol_2");
        lc2.Ports.Should().NotBeEmpty();
        lc2.Ports.OfType<OutputLight>().First().ConfigX.OfType<ConfigX16>().Should().HaveCount(2);
        lc2.Macros.Should().NotBeEmpty();
        lc2.Macros[0].MacroParameters.Should().HaveCount(3);
        lc2.Accessories.Should().NotBeEmpty();

        AssertRoundTripXmlAndJson(definition);
    }

    [TestMethod]
    public void SimulationDefinition3_ShouldRoundTripAllBidib21AndSim30Fields_BetweenXmlAndJson()
    {
        var definition = new SimulationDefinition3
        {
            BidibNode = new BidibSimulationNode
            {
                Address = "0",
                UniqueId = 0x05340d680064ea,
                Protocol = "0.8",
                FirmwareRelease = "3.14.23",
                VidPid = "V 0D P 0084",
                RelatedNodes =
                [
                    [0x05, 0x34, 0x0D, 0x68, 0x00, 0x64, 0xEB],
                    [0x40, 0x00, 0xFF, 0xA1, 0xFF, 0xF0, 0x01]
                ],
                ConfigurationVariables =
                [
                    new ConfigurationVariable { Name = "1", Value = "2", DefaultValue = "0", Description = "Mode", Timeout = true }
                ],
                Ports =
                [
                    new OutputLight
                    {
                        Number = 0,
                        OutputMap = 3,
                        ConfigX =
                        [
                            new ConfigX8 { ConfigXCodeId = 1, Name = "BIDIB_PCFG_LEVEL_PORT_ON", Value = 255 },
                            new ConfigX16 { ConfigXCodeId = 67, Name = "BIDIB_PCFG_DIMM_UP_8_8", Value = 2176 },
                            new ConfigX24 { ConfigXCodeId = 129, Name = "BIDIB_PCFG_RECONFIG", Value = 513 }
                        ]
                    },
                    new OutputServo { Number = 1, CurveFormUp = 1, CurveFormDown = 2, ServoExtra = 3 },
                    new OutputSound { Number = 2, PulseTime = 50 },
                    new OutputSwitch { Number = 3, IoBehaviour = IoBehaviour.OutputLowActive, LoadType = LoadType.MagCoilWithLimitstop },
                    new InputKey { Number = 4, IoInputBehaviour = IoInputBehaviour.ActiveHighPulldown }
                ],
                Macros =
                [
                    new Macro
                    {
                        Number = 0,
                        MacroParameters =
                        [
                            new MacroParameterClockStart { IsEnabled = true, Weekday = "EveryDay", PeriodicalRepetition = "EveryHour" }
                        ],
                        MacroPoints =
                        [
                            new MacroPointOutputMotor { Delay = 1, OutputNumber = 0, Direction = DirectionType.Forward },
                            new MacroPointServoMoveQuery { OutputNumber = 1 },
                            new MacroPointOutputSwitchPair { Delay = 0, OutputNumber = 2, Function = FunctionOutputSwitch.On }
                        ]
                    }
                ],
                Accessories =
                [
                    new Accessory { Number = 0, Name = "Acc0", MacroMapped = true }
                ]
            }
        };

        AssertRoundTripXmlAndJson(definition);
    }

    private static void AssertRoundTripXmlAndJson(SimulationDefinition3 original)
    {
        var ioService = new IoService(NullLogger<IoService>.Instance);
        var xmlService = new XmlService(ioService, NullLoggerFactory.Instance);
        var jsonService = new JsonService(NullLoggerFactory.Instance);
        var tempJson = Path.Combine(Path.GetTempPath(), $"sim-rt-{Guid.NewGuid():N}.json");
        var tempXml = Path.Combine(Path.GetTempPath(), $"sim-rt-{Guid.NewGuid():N}.xml");

        try
        {
            // Model -> JSON -> Model
            jsonService.SaveToFile(original, tempJson).Should().BeTrue();
            var fromJson = jsonService.LoadFromFile<SimulationDefinition3>(tempJson);
            fromJson.Should().NotBeNull();
            fromJson.Should().BeEquivalentTo(original);

            // JSON-loaded Model -> XML -> Model
            xmlService.SaveToFile(fromJson, tempXml,
            [
                new XmlNamespace(string.Empty, Namespaces.Simulation30NamespaceUrl, "simulation-3.0.xsd"),
                new XmlNamespace("b21", Namespaces.BiDiB21NamespaceUrl, "bidib-2.1.xsd")
            ]).Should().BeTrue();
            var fromXml = xmlService.LoadFromFile<SimulationDefinition3>(tempXml);
            fromXml.Should().NotBeNull();
            fromXml.Should().BeEquivalentTo(original);
        }
        finally
        {
            if (File.Exists(tempJson)) { File.Delete(tempJson); }
            if (File.Exists(tempXml)) { File.Delete(tempXml); }
        }
    }

    private static void ValidateLegacyXml(SimulationDefinition definition)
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