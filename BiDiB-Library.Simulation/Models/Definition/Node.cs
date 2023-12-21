using System;
using System.Collections;
using System.ComponentModel;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml.Serialization;
using Newtonsoft.Json;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Models.Definition;

[XmlInclude(typeof(Hub))]
[XmlInclude(typeof(Master))]
[Serializable]
[XmlType(TypeName = "NodeType", Namespace = Namespaces.SimulationNamespaceUrl)]
[DataContract(Namespace = Namespaces.SimulationNamespaceUrl)]
[JsonConverter(typeof(NodeConverter))]
public class Node
{
    private byte[] uniqueId;
    private string uniqueIdString;

    [XmlElement("BACKLIGHT")]
    [DataMember(Name = "backlightPorts")]
    public BacklightPort BacklightPorts { get; set; }

    [XmlElement("LPORT")] 
    [DataMember(Name = "lightPorts")]
    public LightPort LightPorts { get; set; }

    [XmlElement("SPORT")] 
    [DataMember(Name = "switchPorts")]
    public SwitchPort SwitchPorts { get; set; }

    [XmlElement("INPUT")]
    [DataMember(Name = "inputPorts")]
    public InputPort InputPorts { get; set; }

    [XmlElement("SERVO")] 
    [DataMember(Name = "servoPorts")]
    public ServoPort ServoPorts { get; set; }

    [XmlElement("SOUND")] 
    [DataMember(Name = "soundPorts")]
    public SoundPort SoundPorts { get; set; }

    [XmlElement("MOTOR")] 
    [DataMember(Name = "motorPorts")]
    public MotorPort MotorPorts { get; set; }

    [XmlElement("DmxChannels")] 
    [DataMember(Name = "dmxChannels")]
    public DmxChannels DmxChannels { get; set; }

    [XmlArrayItem("feature", IsNullable = false)]
    [XmlArray("Features")]
    [DataMember(Name = "features")]
    public FeatureType[] Features { get; set; }

    [XmlArrayItem("cv", IsNullable = false)]
    [XmlArray("CVs")]
    [DataMember(Name = "cvs")]
    public Cv[] CVs { get; set; }


    [DataMember(Name = "uniqueId")]
    [XmlAttribute("uniqueId")]
    public string UniqueIdString
    {
        get => uniqueIdString;
        set
        {
            uniqueIdString = value;

            UniqueId = Enumerable.Range(0, uniqueIdString.Length)
                .Where(x => x % 2 == 0)
                .Select(x => Convert.ToByte(uniqueIdString.Substring(x, 2), 16))
                .ToArray();
        }
    }

    [XmlIgnore]
    public byte[] UniqueId
    {
        get => uniqueId;
        set
        {
            uniqueId = value;
            UpdateNodeInfo();
        }
    }

    [XmlIgnore] 
    public long UniqueIdLong { get; private set; }

    [XmlAttribute("protocolVersion")]
    [DefaultValue("0.5")]
    [DataMember(Name = "protocolVersion")] 
    public string ProtocolVersion { get; set; } = "0.5";

    [XmlAttribute("className")]
    [DataMember(Name = "className")]
    public string ClassName { get; set; }

    [XmlAttribute("address")]
    [DataMember(Name = "address")]
    public string Address { get; set; }

    [XmlAttribute("autoAddFeature")] 
    [DataMember(Name = "autoAddFeature")]
    public bool AutoAddFeature { get; set; }

    [XmlAttribute("productName")]
    [DataMember(Name = "productName")] 
    public string ProductName { get; set; }

    [XmlAttribute("userName")]
    [DataMember(Name = "userName")] 
    public string UserName { get; set; }

    [XmlAttribute("softwareVersion")]
    [DefaultValue("0.0.1")]
    [DataMember(Name = "softwareVersion")]
    public string SoftwareVersion { get; set; } = "0.0.1";

    [XmlIgnore] 
    public byte ClassId { get; private set; }

    [XmlIgnore] 
    public byte ClassIdExtended { get; private set; }

    [XmlIgnore] 
    public int ManufacturerId { get; private set; }

    [XmlIgnore] 
    public int ProductId { get; private set; }

    private void UpdateNodeInfo()
    {
        //Array.Reverse(UniqueId);

        ClassId = UniqueId[0];
        ClassIdExtended = UniqueId[1];
        ManufacturerId = UniqueId[2];

        BitArray pidBits = new BitArray(new[] { UniqueId[3], UniqueId[4], UniqueId[5], UniqueId[6] });

        int newPid = 0;

        for (int i = 0; i < 16; i++)
        {
            if (pidBits[i])
            {
                newPid += Convert.ToInt32(Math.Pow(2, i));
            }
        }

        ProductId = newPid;

        byte[] uniqueIdBytes = new byte[8];
        Array.Reverse(UniqueId);
        Array.Copy(UniqueId, 0, uniqueIdBytes, 0, 7);
        UniqueIdLong = BitConverter.ToInt64(uniqueIdBytes, 0);
    }

    public byte[] GetAddress()
    {
        return Address.Split('.').Select(byte.Parse).ToArray();
    }
}