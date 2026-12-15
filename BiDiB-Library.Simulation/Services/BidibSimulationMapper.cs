using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Simulation.Models.Definition;
using DefinitionNode = org.bidib.Net.Simulation.Models.Definition.Node;
using BiDiBPort = org.bidib.Net.Core.Models.BiDiB.Port;

namespace org.bidib.Net.Simulation.Services;

internal static class BidibSimulationMapper
{
    /// <summary>
    /// Maps the old (legacy/JSON) <see cref="SimulationDefinition"/> to the canonical
    /// <see cref="SimulationDefinition3"/> model used throughout the simulation pipeline.
    /// </summary>
    internal static SimulationDefinition3 Map(SimulationDefinition simulationDefinition)
    {
        if (simulationDefinition?.Master == null)
        {
            return null;
        }

        var masterNode = MapNode(simulationDefinition.Master, simulationDefinition.Master.Nodes);
        return new SimulationDefinition3 { BidibNode = masterNode };
    }

    private static BidibSimulationNode MapNode(DefinitionNode src, DefinitionNode[] subNodes = null)
    {
        var node = new BidibSimulationNode
        {
            Address = src.Address,
            ClassName = src.ClassName,
            UserName = src.UserName,
            ProductName = src.ProductName,
            AutoAddFeature = src.AutoAddFeature,
            Protocol = src.ProtocolVersion ?? "0.5",
            FirmwareRelease = src.SoftwareVersion ?? "0.0.1",
            // UniqueId long encoding is identical between Definition.Node.UniqueIdLong
            // and Core.Models.BiDiB.Node.UniqueId (both store byte[0]=classId as MSB)
            UniqueId = src.UniqueIdLong
        };

        if (src.Features is { Length: > 0 })
        {
            node.Features =
            [
                .. src.Features
                    .Select(f =>
                        !Enum.TryParse(f.Type, out BiDiBFeature featureType)
                            ? null
                            : new Feature { FeatureId = (byte)featureType, Value = (byte)f.Value, Name = f.Type })
                    .Where(f => f != null)
            ];
        }

        if (src.CVs is { Length: > 0 })
        {
            node.ConfigurationVariables = Array.ConvertAll(src.CVs, cv => new ConfigurationVariable
            {
                Name = cv.Number,
                Value = cv.Value,
                Description = cv.Description
            });
        }

        var ports = MapPorts(src);
        if (ports.Count > 0)
        {
            node.Ports = [.. ports];
        }

        if (subNodes is { Length: > 0 })
        {
            node.SubNodes = subNodes.Select(n =>
            {
                var childSubNodes = n is IHasSubNodes hasNodes ? hasNodes.Nodes : null;
                return MapNode(n, childSubNodes);
            }).ToArray();
        }

        return node;
    }

    private static List<BiDiBPort> MapPorts(DefinitionNode src)
    {
        var ports = new List<BiDiBPort>();

        AddBacklightPorts(src, ports);
        AddLightPorts(src, ports);
        AddSimplePorts(ports, src.SwitchPorts, i => new OutputSwitch { Number = i });
        AddSimplePorts(ports, src.InputPorts, i => new InputKey { Number = i });
        AddSimplePorts(ports, src.ServoPorts, i => new OutputServo { Number = i });
        AddSimplePorts(ports, src.SoundPorts, i => new OutputSound { Number = i });
        AddSimplePorts(ports, src.MotorPorts, i => new OutputMotor { Number = i });

        return ports;
    }

    private static void AddLightPorts(DefinitionNode src, List<BiDiBPort> ports)
    {
        if (src.LightPorts is not { Count: > 0 } light)
        {
            return;
        }

        var overrides = light.Ports?.ToDictionary(p => p.PortId) ?? [];
        for (var i = 0; i < light.Count; i++)
        {
            var port = new OutputLight { Number = i };
            if (overrides.TryGetValue(i, out var p))
            {
                port.BrightnessOff = p.IntensityOff;
                port.BrightnessOn = p.IntensityOn;
                port.DimmingUpSpeed = p.DimSlopeUp;
                port.DimmingDownSpeed = p.DimSlopeDown;
                port.TransitionTime = p.TransitionTime;
                if (!string.IsNullOrWhiteSpace(p.RgbValue)
                    && int.TryParse(p.RgbValue, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                {
                    port.Rgb = rgb;
                }
            }

            ports.Add(port);
        }
    }

    private static void AddBacklightPorts(DefinitionNode src, List<BiDiBPort> ports)
    {
        if (src.BacklightPorts is not { Count: > 0 } backlight)
        {
            return;
        }

        var overrides = backlight.Ports?.ToDictionary(p => p.PortId) ?? [];
        for (var i = 0; i < backlight.Count; i++)
        {
            var port = new OutputBacklight { Number = i };
            if (overrides.TryGetValue(i, out var p))
            {
                port.DmxChannel = p.DmxMapping;
                port.DimmingUpSpeed = p.DimSlopeUp;
                port.DimmingDownSpeed = p.DimSlopeDown;
            }

            ports.Add(port);
        }
    }

    private static void AddSimplePorts(List<BiDiBPort> ports, Models.Definition.Port source,
        Func<int, BiDiBPort> factory)
    {
        if (source is not { Count: > 0 })
        {
            return;
        }

        for (var i = 0; i < source.Count; i++)
        {
            ports.Add(factory(i));
        }
    }
}