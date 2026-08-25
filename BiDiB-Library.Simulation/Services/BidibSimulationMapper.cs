using System;
using System.Linq;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Simulation.Models.Definition;
using DefinitionNode = org.bidib.Net.Simulation.Models.Definition.Node;

namespace org.bidib.Net.Simulation.Services;

internal static class BidibSimulationMapper
{
    /// <summary>
    /// Maps the old (legacy/JSON) <see cref="SimulationDefinition"/> to the canonical
    /// <see cref="SimulationDefinition3"/> model used throughout the simulation pipeline.
    /// </summary>
    public static SimulationDefinition3 Map(SimulationDefinition simulationDefinition)
    {
        if (simulationDefinition?.Master == null)
            return null;

        var masterNode = MapNode(simulationDefinition.Master, simulationDefinition.Master.Nodes);
        return new SimulationDefinition3 { BidibNodes = [masterNode] };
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
            node.Features = src.Features
                .Select(f =>
                {
                    if (!Enum.TryParse(f.Type, out BiDiBFeature featureType))
                        return null;
                    return new Feature { FeatureId = (byte)featureType, Value = (byte)f.Value };
                })
                .Where(f => f != null)
                .ToArray();
        }

        if (src.CVs is { Length: > 0 })
        {
            node.ConfigurationVariables = Array.ConvertAll(src.CVs, cv => new ConfigurationVariable
            {
                Name = cv.Number,
                Value = cv.Value
            });
        }

        if (subNodes is { Length: > 0 })
        {
            node.SubNodes = new BidibSimulationSubNodes
            {
                BidibNodes = subNodes.Select(n =>
                {
                    var childSubNodes = n is IHasSubNodes hasNodes ? hasNodes.Nodes : null;
                    return MapNode(n, childSubNodes);
                }).ToArray()
            };
        }

        return node;
    }
}