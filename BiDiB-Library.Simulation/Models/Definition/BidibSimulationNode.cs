using System.Collections.Generic;
using System.Xml.Serialization;
using Newtonsoft.Json;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[XmlType("SimulationBidibNodeType", Namespace = Namespaces.Simulation30NamespaceUrl)]
public class BidibSimulationNode : Core.Models.BiDiB.Node
{
    // Shadows Core.Node.Address (byte[], XmlIgnore) with the string address from XML
    [XmlAttribute("address")]
    [JsonProperty(Order = 1)]
    public new string Address { get; set; }

    [XmlAttribute("className")]
    [JsonProperty(Order = 2)]
    public string ClassName { get; set; }

    [XmlAttribute("autoAddFeature")]
    [JsonProperty(Order = 10)]
    public bool AutoAddFeature { get; set; }

    // Attributes from bidib2:Node not present in Core.Node
    [XmlAttribute("productName")]
    [JsonProperty(Order = 6)]
    public string ProductName { get; set; }

    [XmlAttribute("firmwareRelease")]
    [JsonProperty(Order = 9)]
    public string FirmwareRelease { get; set; }

    [XmlAttribute("protocol")]
    [JsonProperty(Order = 8)]
    public string Protocol { get; set; }
    
    [XmlArray("subNodes")]
    [XmlArrayItem("bidibNode", IsNullable = false, Namespace = Namespaces.Simulation30NamespaceUrl)]
    [JsonProperty(Order = 40)]
    public BidibSimulationNode[] SubNodes { get; set; }

    /// <summary>
    /// Optional per-port signal quality start values (portNumber -> quality 0..100)
    /// extracted from the simulation file without polluting Core.Models.BiDiB.FeedbackPort.
    /// </summary>
    [XmlIgnore]
    [JsonIgnore]
    public Dictionary<int, int> FeedbackPortSignalQualities { get; set; } = [];
}

