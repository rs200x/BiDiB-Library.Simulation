using System;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[Serializable]
[XmlType(AnonymousType = true, Namespace = Namespaces.SimulationNamespaceUrl)]
[XmlRoot("simulation", Namespace = Namespaces.SimulationNamespaceUrl, IsNullable = false)]
[DataContract]
public class SimulationDefinition
{
    [XmlElement("master")]
    [DataMember(Name = "master")]
    public Master Master { get; set; }

    public static readonly SimulationDefinition Sample = new ()
    {
        Master = new Master
        {
            Address = "0",
            UniqueId = new byte[] { 0x05, 0x34, 0x0d, 0x68, 0x00, 0x64, 0xea },
            ProtocolVersion = "0.6",
            SoftwareVersion = "2.04.03",
            Nodes = new []
            {
                new Node
                {
                    Address = "1",
                    UniqueId = BitConverter.GetBytes(19_421_831_240_889_362),
                    ProtocolVersion = "0.7",
                    SoftwareVersion = "0.00.04"
                },
                new Hub
                {
                    Address = "2",
                    UniqueId = BitConverter.GetBytes(36_310_329_742_879_466),
                    ProtocolVersion = "0.6",
                    SoftwareVersion = "1.00.00",
                    Nodes = new[]
                    {
                        new Node
                        {
                            Address = "1",
                            UniqueId = BitConverter.GetBytes(1_407_431_181_033_870),
                            ProtocolVersion = "0.6",
                            SoftwareVersion = "1.01.00"
                        }
                    }
                },
                new Node
                {
                    Address = "3",
                    UniqueId = BitConverter.GetBytes(1_407_422_681_033_871),
                    ProtocolVersion = "0.6",
                    SoftwareVersion = "1.00.00"
                }
            }
        }
    };
}