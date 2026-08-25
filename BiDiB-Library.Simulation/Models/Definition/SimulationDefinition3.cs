using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[XmlRoot("bidibSimulation", Namespace = Namespaces.Simulation30NamespaceUrl)]
public class SimulationDefinition3
{
    [XmlElement("bidibNode", Namespace = Namespaces.Simulation30NamespaceUrl)]
    public BidibSimulationNode[] BidibNodes { get; set; }
}