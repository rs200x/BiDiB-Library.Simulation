using System;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[Serializable]
[XmlType(TypeName = "BacklightPortType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract]
public class BacklightPort : Port
{
    [XmlElement("port")]
    [DataMember(Name = "ports")]
    public BacklightPortParams[] Ports { get; set; }
}