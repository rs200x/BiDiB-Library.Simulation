using System;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using Newtonsoft.Json;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[Serializable]
[XmlType(TypeName = "HubType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract(Name = "hub")]
public class Hub : Node, IHasSubNodes
{
    [JsonProperty("$type")]
    [XmlIgnore]
    public static string Type => "HubType";
        
    [XmlArrayItem("node", IsNullable = false)]
    [XmlArray("subNodes")]
    [DataMember(Name = "subNodes")]
    public Node[] Nodes { get; set; }
}