using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[XmlType("SimulationBidibNodeType", Namespace = Namespaces.Simulation30NamespaceUrl)]
public class BidibSimulationNode : org.bidib.Net.Core.Models.BiDiB.Node
{
    // Shadows Core.Node.Address (byte[], XmlIgnore) with the string address from XML
    [XmlAttribute("address")]
    public new string Address { get; set; }

    [XmlAttribute("className")]
    public string ClassName { get; set; }

    [XmlAttribute("autoAddFeature")]
    public bool AutoAddFeature { get; set; }

    // Attributes from bidib2:Node not present in Core.Node
    [XmlAttribute("productName")]
    public string ProductName { get; set; }

    [XmlAttribute("firmwareRelease")]
    public string FirmwareRelease { get; set; }

    [XmlAttribute("protocol")]
    public string Protocol { get; set; }
    
    [XmlArray("subNodes")]
    [XmlArrayItem("bidibNode", IsNullable = false, Namespace = Namespaces.Simulation30NamespaceUrl)]
    public BidibSimulationNode[] SubNodes { get; set; }
}

