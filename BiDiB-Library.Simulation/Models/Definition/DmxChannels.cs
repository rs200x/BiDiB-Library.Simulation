using System;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[Serializable]
[XmlType(TypeName = "DmxChannelsType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract]
public class DmxChannels
{
    [XmlElement("channel")]
    [DataMember(Name = "channels")]
    public DmxChannelParams[] Channels { get; set; }

    [XmlAttribute("count")]
    [DataMember(Name = "count")]
    public int Count { get; set; }
}