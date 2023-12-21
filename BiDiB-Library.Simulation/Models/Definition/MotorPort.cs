using System;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[Serializable]
[XmlType(TypeName = "MotorPortType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract]
public class MotorPort : Port { }