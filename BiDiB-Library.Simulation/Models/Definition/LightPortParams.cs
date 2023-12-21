using System;
using System.ComponentModel;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[Serializable]
[XmlType(TypeName = "LightPortParamsType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract]
public class LightPortParams : PortParams
{
    [XmlAttribute("intensityOff")]
    [DefaultValue(0)]
    [DataMember(Name = "intensityOff")]
    public int IntensityOff { get; set; }

    [XmlAttribute("intensityOn")]
    [DefaultValue(0)]
    [DataMember(Name = "intensityOn")]
    public int IntensityOn { get; set; }

    [XmlAttribute("rgbValue")]
    [DataMember(Name = "rgbValue")]
    public string RgbValue { get; set; }

    [XmlAttribute("transitionTime")]
    [DataMember(Name = "transitionTime")]
    public int TransitionTime { get; set; }
}