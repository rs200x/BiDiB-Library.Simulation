using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[XmlRoot("bidibSimulation", Namespace = Namespaces.Simulation30NamespaceUrl)]
public class SimulationDefinition3
{
    [XmlElement("bidibNode", Namespace = Namespaces.Simulation30NamespaceUrl)]
    public BidibSimulationNode BidibNode { get; set; }
    
    public static readonly SimulationDefinition3 Sample = new ()
    {
        BidibNode = new BidibSimulationNode
        {
            Address = "0",
            UniqueId = 0x05340d680064ea,
            Protocol = "0.6",
            FirmwareRelease = "2.04.03",
            SubNodes = new []
            {
                new BidibSimulationNode
                {
                    Address = "1",
                    UniqueId = 19_421_831_240_889_362,
                    Protocol = "0.7",
                    FirmwareRelease = "0.00.04"
                },
                new BidibSimulationNode
                {
                    Address = "2",
                    UniqueId = 36_310_329_742_879_466,
                    Protocol = "0.6",
                    FirmwareRelease = "1.00.00",
                    SubNodes = new[]
                    {
                        new BidibSimulationNode
                        {
                            Address = "1",
                            UniqueId = 1_407_431_181_033_870,
                            Protocol = "0.6",
                            FirmwareRelease = "1.01.00"
                        }
                    }
                },
                new BidibSimulationNode
                {
                    Address = "3",
                    UniqueId = 1_407_422_681_033_871,
                    Protocol = "0.6",
                    FirmwareRelease = "1.00.00"
                }
            }
        }
    };
}