using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Simulation.Models.Definition;

namespace org.bidib.Net.Simulation.Services;

/// <summary>
/// Serializes and deserializes <see cref="SimulationDefinition3"/> XML files using schema 3.0
/// and BiDiB 2.1 namespaces.
/// </summary>
public static class SimulationXmlSerializer
{
    private static readonly Lazy<XmlSerializer> Serializer = new(CreateSerializer);

    public static SimulationDefinition3 Deserialize(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        using var reader = XmlReader.Create(filePath);
        return Serializer.Value.Deserialize(reader) as SimulationDefinition3;
    }

    public static void Serialize(SimulationDefinition3 definition, string filePath)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        var namespaces = new XmlSerializerNamespaces();
        namespaces.Add(string.Empty, Namespaces.Simulation30NamespaceUrl);
        namespaces.Add("b21", Namespaces.BiDiB21NamespaceUrl);

        var settings = new XmlWriterSettings { Indent = true };
        using var writer = XmlWriter.Create(filePath, settings);
        Serializer.Value.Serialize(writer, definition, namespaces);
    }

    private static XmlSerializer CreateSerializer()
    {
        // shortcut: Core still tags Macro/MacroParameter/MacroPoint/CV/FeedbackPort/Flag with bidib/2.0; remove overrides once Core moves them to bidib/2.1
        var overrides = new XmlAttributeOverrides();

        Type[] bidib21Types =
        [
            typeof(Macro),
            typeof(MacroParameter),
            typeof(MacroParameterSlowdown),
            typeof(MacroParameterRepeat),
            typeof(MacroParameterClockStart),
            typeof(MacroPoint),
            typeof(MacroPointAccessoryNotification),
            typeof(MacroPointCriticalSection),
            typeof(MacroPointServoMoveQuery),
            typeof(MacroPointDelay),
            typeof(MacroPointFlag),
            typeof(MacroPointInput),
            typeof(MacroPointMacro),
            typeof(MacroPointOutput),
            typeof(MacroPointOutputAnalog),
            typeof(MacroPointOutputBacklight),
            typeof(MacroPointOutputLight),
            typeof(MacroPointOutputSwitchPair),
            typeof(MacroPointOutputMotor),
            typeof(MacroPointOutputServo),
            typeof(MacroPointOutputSound),
            typeof(MacroPointOutputSwitch),
            typeof(ConfigurationVariable),
            typeof(FeedbackPort),
            typeof(Flag)
        ];

        foreach (var type in bidib21Types)
        {
            overrides.Add(type, new XmlAttributes
            {
                XmlType = new XmlTypeAttribute(type.Name) { Namespace = Namespaces.BiDiB21NamespaceUrl }
            });
        }

        // Core's MacroPoint/MacroPointOutput omit XmlInclude for MacroPointServoMoveQuery and MacroPointOutputSwitchPair
        return new XmlSerializer(
            typeof(SimulationDefinition3),
            overrides,
            [typeof(MacroPointServoMoveQuery), typeof(MacroPointOutputSwitchPair)],
            null,
            null);
    }
}
