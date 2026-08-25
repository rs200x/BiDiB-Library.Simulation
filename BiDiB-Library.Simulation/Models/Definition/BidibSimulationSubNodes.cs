using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

public class BidibSimulationSubNodes
{
    [XmlElement("bidibNode", Namespace = Namespaces.Simulation30NamespaceUrl)]
    public BidibSimulationNode[] BidibNodes { get; set; }
}