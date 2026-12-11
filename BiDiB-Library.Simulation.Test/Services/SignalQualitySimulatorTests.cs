using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Models.Messages.Input;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.Nodes;
using org.bidib.Net.Simulation.Models.VehicleData;
using org.bidib.Net.Simulation.Services;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Services;

[TestClass]
[TestCategory(TestCategory.UnitTest)]
public class SignalQualitySimulatorTests
{
    [TestMethod]
    public void ResolveInitialQuality_ShouldFollowPrecedenceOrder()
    {
        var sim = new SignalQualitySimulator(new Random(42), portDegradationChance: 0, vehicleDegradationChance: 0);
        sim.ConfigurePortStartQuality("1", 0, 80);
        sim.ConfigurePortStartQuality("1", 1, 75);
        sim.LoadVehicleData(new VehicleDataConfig
        {
            Vehicles =
            [
                new VehicleDataDefinition
                {
                    Address = 3,
                    SignalQuality = 90,
                    FeedbackPorts =
                    [
                        new VehicleFeedbackPortData { NodeAddress = "1", PortNumber = 0, SignalQuality = 65 }
                    ]
                }
            ]
        });

        // 1. Vehicle-specific port value wins over vehicle global and port value
        sim.ResolveInitialQuality("1", 0, 3).Should().Be(65);
        // 2. Global vehicle value wins over port value when no vehicle-port override exists
        sim.ResolveInitialQuality("1", 1, 3).Should().Be(90);
        // 3. Port value from simulation file wins when vehicle has no config
        sim.ResolveInitialQuality("1", 0, 10).Should().Be(80);
        // 4. Default 100 % when nothing is configured
        sim.ResolveInitialQuality("2", 5, 10).Should().Be(100);
    }

    [TestMethod]
    public void ResolveInitialQuality_ShouldIgnoreInvalidOutOfRangeValues()
    {
        var sim = new SignalQualitySimulator(new Random(42), portDegradationChance: 0, vehicleDegradationChance: 0);
        sim.ConfigurePortStartQuality("1", 0, 150); // invalid -> ignored
        sim.ConfigurePortStartQuality("1", 1, 82);  // valid
        sim.LoadVehicleData(new VehicleDataConfig
        {
            Vehicles =
            [
                new VehicleDataDefinition
                {
                    Address = 3,
                    SignalQuality = -5, // invalid -> ignored
                    FeedbackPorts =
                    [
                        new VehicleFeedbackPortData { NodeAddress = "1", PortNumber = 1, SignalQuality = 200 } // invalid -> ignored
                    ]
                }
            ]
        });

        sim.ResolveInitialQuality("1", 0, 3).Should().Be(100);
        sim.ResolveInitialQuality("1", 1, 3).Should().Be(82);
    }

    [TestMethod]
    public void PortDegradation_ShouldAffectMultipleVehicles_AndCleanPortShouldRestore()
    {
        var sim = new SignalQualitySimulator(new Random(42), portDegradationChance: 0, vehicleDegradationChance: 0);

        sim.DegradePort("1", 2, 35);

        sim.GetSignalQuality("1", 2, 3, advanceDegradation: false).Should().Be(65);
        sim.GetSignalQuality("1", 2, 7, advanceDegradation: false).Should().Be(65);
        sim.GetSignalQuality("1", 3, 3, advanceDegradation: false).Should().Be(100);

        sim.CleanPort("1", 2);

        sim.GetSignalQuality("1", 2, 3, advanceDegradation: false).Should().Be(100);
        sim.GetSignalQuality("1", 2, 7, advanceDegradation: false).Should().Be(100);
    }

    [TestMethod]
    public void VehicleDegradation_ShouldAffectMultiplePorts_AndCleanVehicleShouldRestore()
    {
        var sim = new SignalQualitySimulator(new Random(42), portDegradationChance: 0, vehicleDegradationChance: 0);

        sim.DegradeVehicle(3, 40);

        sim.GetSignalQuality("1", 0, 3, advanceDegradation: false).Should().Be(60);
        sim.GetSignalQuality("2", 4, 3, advanceDegradation: false).Should().Be(60);
        sim.GetSignalQuality("1", 0, 4, advanceDegradation: false).Should().Be(100);

        sim.CleanVehicle(3);

        sim.GetSignalQuality("1", 0, 3, advanceDegradation: false).Should().Be(100);
        sim.GetSignalQuality("2", 4, 3, advanceDegradation: false).Should().Be(100);
    }

    [TestMethod]
    public void RandomDegradation_ShouldDecreaseQualityOverTime_AndWireValueShouldBeInverted()
    {
        var sim = new SignalQualitySimulator(new Random(1234), portDegradationChance: 0.5, vehicleDegradationChance: 0.5, minDegradationStep: 2, maxDegradationStep: 5);

        var first = sim.GetSignalQuality("1", 0, 3, advanceDegradation: false);
        var last = first;
        for (var i = 0; i < 25; i++)
        {
            last = sim.GetSignalQuality("1", 0, 3, advanceDegradation: true);
        }

        first.Should().Be(100);
        last.Should().BeLessThan(first);
        last.Should().BeInRange(0, 100);

        var wire = sim.GetWireSignalQuality("1", 0, 3, advanceDegradation: false);
        wire.Should().Be((byte)(100 - last));
    }

    [TestMethod]
    public void GbmBoostMaster_ShouldPreserveDefaultCvSeeds_AndMergeVehicleDataWithoutDuplicates()
    {
        var master = new GbmBoostMaster();

        // Default seeds from GbmBoostMaster must be preserved
        master.GetVehicleCvs(3).Should().Contain(cv => cv.Number == 8 && cv.Value == 145);
        master.GetVehicleCvs(27).Should().Contain(cv => cv.Number == 250 && cv.Value == 127);
        master.GetVehicleCvs(90).Should().Contain(cv => cv.Number == 111 && cv.Value == 50);

        var initialCountFor3 = master.GetVehicleCvs(3).Count;

        // Applying vehicle data overrides existing CV without duplicating and adds new CV / vehicle
        master.ApplyVehicleData(new VehicleDataConfig
        {
            Vehicles =
            [
                new VehicleDataDefinition
                {
                    Address = 3,
                    ConfigurationVariables =
                    [
                        new VehicleCvData { Number = 8, Value = 99 },
                        new VehicleCvData { Number = 42, Value = 12 }
                    ]
                },
                new VehicleDataDefinition
                {
                    Address = 500,
                    ConfigurationVariables =
                    [
                        new VehicleCvData { Number = 1, Value = 5 }
                    ]
                }
            ]
        });

        var cvsFor3 = master.GetVehicleCvs(3);
        cvsFor3.Count.Should().Be(initialCountFor3 + 1);
        cvsFor3.Count(cv => cv.Number == 8).Should().Be(1);
        cvsFor3.First(cv => cv.Number == 8).Value.Should().Be(99);
        cvsFor3.First(cv => cv.Number == 42).Value.Should().Be(12);

        master.GetVehicleCvs(500).Should().ContainSingle(cv => cv.Number == 1 && cv.Value == 5);
    }

    [TestMethod]
    public void LoadVehicleData_ShouldLoadCompanionJsonForXmlSimulationFile()
    {
        var ioService = new Mock<IIoService>();
        var xmlService = new Mock<IXmlService>();
        var jsonService = new Mock<IJsonService>();
        var expected = new VehicleDataConfig { Vehicles = [new VehicleDataDefinition { Address = 3, SignalQuality = 85 }] };

        ioService.Setup(x => x.FileExists("path/simulation_vehicle_data.json")).Returns(true);
        jsonService.Setup(x => x.LoadFromFile<VehicleDataConfig>("path/simulation_vehicle_data.json")).Returns(expected);

        var loader = new SimulationFileLoader(ioService.Object, xmlService.Object, jsonService.Object, NullLogger<SimulationFileLoader>.Instance);
        var loaded = loader.LoadVehicleData("path/simulation.xml");

        loaded.Should().BeSameAs(expected);
    }

    [TestMethod]
    public void Load_ShouldExtractPortSignalQualitiesFromXmlV30_WithoutCoreFeedbackPortProperties()
    {
        var ioService = new Mock<IIoService>();
        var xmlService = new Mock<IXmlService>();
        var jsonService = new Mock<IJsonService>();

        var def = new SimulationDefinition3
        {
            BidibNode = new BidibSimulationNode
            {
                Address = "0",
                SubNodes = [new BidibSimulationNode { Address = "1" }]
            }
        };

        const string xml = """
            <bidibSimulation xmlns="http://www.bidib.org/jbidibc/simulation/nodes/3.0" xmlns:ns2="http://www.bidib.org/schema/bidib/2.0">
                <bidibNode address="0">
                    <subNodes>
                        <bidibNode address="1">
                            <ns2:feedbackPorts>
                                <ns2:feedbackPort number="0" name="Port0" signalQuality="72" />
                                <ns2:feedbackPort number="1" name="Port1" />
                            </ns2:feedbackPorts>
                        </bidibNode>
                    </subNodes>
                </bidibNode>
            </bidibSimulation>
            """;

        ioService.Setup(x => x.GetFileExtension("sim.xml")).Returns(".xml");
        ioService.Setup(x => x.GetData("sim.xml")).Returns(xml);
        xmlService.Setup(x => x.FileHasNamespace("sim.xml", Namespaces.Simulation30NamespaceUrl)).Returns(true);
        xmlService.Setup(x => x.LoadFromFile<SimulationDefinition3>("sim.xml")).Returns(def);

        var loader = new SimulationFileLoader(ioService.Object, xmlService.Object, jsonService.Object, NullLogger<SimulationFileLoader>.Instance);
        var loaded = loader.Load("sim.xml");

        loaded.BidibNode.SubNodes[0].FeedbackPortSignalQualities.Should().ContainKey(0).WhoseValue.Should().Be(72);
        loaded.BidibNode.SubNodes[0].FeedbackPortSignalQualities.Should().NotContainKey(1);
    }

    [TestMethod]
    public void Load_ShouldExtractPortSignalQualitiesFromJsonV30()
    {
        var ioService = new Mock<IIoService>();
        var xmlService = new Mock<IXmlService>();
        var jsonService = new Mock<IJsonService>();

        var def = new SimulationDefinition3
        {
            BidibNode = new BidibSimulationNode
            {
                Address = "0",
                SubNodes = [new BidibSimulationNode { Address = "2" }]
            }
        };

        const string json = """
            {
              "bidibNode": {
                "address": "0",
                "subNodes": [
                  {
                    "address": "2",
                    "feedbackPorts": [
                      { "number": 3, "name": "Port3", "signalQuality": 64 },
                      { "number": 4, "name": "Port4" }
                    ]
                  }
                ]
              }
            }
            """;

        ioService.Setup(x => x.GetFileExtension("sim.json")).Returns(".json");
        ioService.Setup(x => x.GetData("sim.json")).Returns(json);
        jsonService.Setup(x => x.LoadFromFile<SimulationDefinition3>("sim.json")).Returns(def);

        var loader = new SimulationFileLoader(ioService.Object, xmlService.Object, jsonService.Object, NullLogger<SimulationFileLoader>.Instance);
        var loaded = loader.Load("sim.json");

        loaded.BidibNode.SubNodes[0].FeedbackPortSignalQualities.Should().ContainKey(3).WhoseValue.Should().Be(64);
        loaded.BidibNode.SubNodes[0].FeedbackPortSignalQualities.Should().NotContainKey(4);
    }

    [TestMethod]
    public void SimulationNode_ShouldEmitSignalQuality_OnlyWhenDynStateIntervalFeatureIsDefined()
    {
        var sim = new SignalQualitySimulator(new Random(42), portDegradationChance: 0, vehicleDegradationChance: 0);
        sim.ConfigurePortStartQuality("1", 0, 82);

        // Node WITH FEATURE_BM_DYN_STATE_INTERVAL (not a GbmBoostNode)
        var emittedWithFeature = new List<byte[]>();
        using var nodeWithFeature = new SimulationNode
        {
            Address = [1],
            Features = [new Feature { FeatureId = (byte)BiDiBFeature.FEATURE_BM_DYN_STATE_INTERVAL, Value = 0 }],
            SignalQualitySimulator = sim
        };
        nodeWithFeature.Initialize(emittedWithFeature.Add);

        nodeWithFeature.SendVehicleSignalQuality(0, 3);

        emittedWithFeature.Should().ContainSingle();
        var msg = new FeedbackDynStateMessage(emittedWithFeature[0]);
        msg.DynState.Should().Be(DynState.SignalQuality);
        msg.FeedbackNumber.Should().Be(0);
        msg.DecoderAddress.Should().Be(3);
        msg.Value.Should().Be(18); // 100 - 82

        // Node WITHOUT FEATURE_BM_DYN_STATE_INTERVAL
        var emittedWithoutFeature = new List<byte[]>();
        using var nodeWithoutFeature = new SimulationNode
        {
            Address = [2],
            Features = [],
            SignalQualitySimulator = sim
        };
        nodeWithoutFeature.Initialize(emittedWithoutFeature.Add);

        nodeWithoutFeature.SendVehicleSignalQuality(0, 3);

        emittedWithoutFeature.Should().BeEmpty();
    }
}
