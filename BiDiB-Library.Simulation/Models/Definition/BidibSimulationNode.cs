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

    [XmlArray("subNodes", Namespace = Namespaces.Simulation30NamespaceUrl)]
    [XmlArrayItem("bidibNode", IsNullable = false, Namespace = Namespaces.Simulation30NamespaceUrl)]
    [JsonProperty(Order = 40)]
    public BidibSimulationNode[] SubNodes { get; set; }

    [XmlArray("relatedNodes", Namespace = Namespaces.Simulation30NamespaceUrl)]
    [XmlArrayItem("uniqueId", DataType = "hexBinary", IsNullable = false, Namespace = Namespaces.Simulation30NamespaceUrl)]
    [JsonProperty(Order = 41)]
    public byte[][] RelatedNodes { get; set; }

    /// <summary>
    /// Optional per-port signal quality start values (portNumber -> quality 0..100)
    /// extracted from the simulation file without polluting Core.Models.BiDiB.FeedbackPort.
    /// </summary>
    [XmlIgnore]
    [JsonIgnore]
    public Dictionary<int, int> FeedbackPortSignalQualities { get; } = [];
}

