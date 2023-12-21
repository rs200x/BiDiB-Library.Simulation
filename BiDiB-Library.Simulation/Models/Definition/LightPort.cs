using System;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[Serializable]
[XmlType(TypeName = "LightPortType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract]
public class LightPort : Port
{
    [XmlElement("port")]
    [DataMember(Name = "ports")]
    public LightPortParams[] Ports { get; set; }
}