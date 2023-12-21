using System;
using System.ComponentModel;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[XmlInclude(typeof(LightPortParams))]
[XmlInclude(typeof(BacklightPortParams))]
[Serializable]
[XmlType(TypeName= "PortParamsType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract]
public abstract class PortParams
{
    [XmlAttribute("portId")]
    [DataMember(Name = "portId")]
    public int PortId { get; set; }

    [XmlAttribute("dmxMapping")]
    [DefaultValue(0)]
    [DataMember(Name = "dmxMapping")]
    public int DmxMapping { get; set; }

    [XmlAttribute("dimSlopeUp")]
    [DefaultValue(1)]
    [DataMember(Name = "dimSlopeUp")]
    public int DimSlopeUp { get; set; } = 1;

    [XmlAttribute("dimSlopeDown")]
    [DefaultValue(1)]
    [DataMember(Name = "dimSlopeDown")]
    public int DimSlopeDown { get; set; } = 1;

    [XmlAttribute("value")]
    [DefaultValue(0)]
    [DataMember(Name = "value")]
    public int Value { get; set; }
}