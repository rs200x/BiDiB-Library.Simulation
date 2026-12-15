using System;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[Serializable]
[XmlType(TypeName = "CvType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract]
public class Cv
{
    [XmlAttribute("number")]
    [DataMember(Name = "number")]
    public string Number { get; set; }

    [XmlAttribute("value")]
    [DataMember(Name = "value")]
    public string Value { get; set; }

    [XmlAttribute("description")]
    [DataMember(Name = "description")]
    public string Description { get; set; }
}