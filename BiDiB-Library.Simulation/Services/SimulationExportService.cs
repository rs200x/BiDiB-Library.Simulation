using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Models.BiDiB.Extensions;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.Definition;

namespace org.bidib.Net.Simulation.Services;

[Export(typeof(ISimulationExportService))]
[PartCreationPolicy(CreationPolicy.Shared)]
[method: ImportingConstructor]
public class SimulationExportService(IJsonService jsonService) : ISimulationExportService
{
    private readonly IJsonService jsonService = jsonService ?? throw new ArgumentNullException(nameof(jsonService));

    public void Export(ICollection<BiDiBNode> nodes, string filePath)
    {
        var root = nodes.FirstOrDefault(x => x.GetAddress() == 0);

        if (root == null)
        {
            // write log
            return;
        }

        var bidibNode = ToSimulationNode(root, [.. nodes]);

        var definition = new SimulationDefinition3
        {
            BidibNode = bidibNode
        };

        var result = jsonService.SaveToFile(definition, filePath);

        if (!result)
        {
            // write log
        }
    }

    private BidibSimulationNode ToSimulationNode(BiDiBNode node, ICollection<BiDiBNode> nodes)
    {
        var children = GetChildren(nodes, node).ToArray();
        var features = node.Features ?? [];
        var feedbackPorts = node.FeedbackPorts;

        return new BidibSimulationNode
        {
            Address = node.Address[^1].ToString(CultureInfo.InvariantCulture),
            UniqueId = node.UniqueId,
            Protocol = node.ProtocolVersionString,
            FirmwareRelease = node.SoftwareVersionString,
            ProductName = node.ProductName,
            UserName = node.FullUserName,
            Features = [.. features.Select(x => new Feature
            {
                FeatureId = x.FeatureId,
                Value = x.Value,
                Name = x.FeatureType.ToString()
            })],
            FeedbackPorts = feedbackPorts is { Length: > 0 }
                ? [.. feedbackPorts.Select(p => new FeedbackPort { Number = p.Number, Name = p.Name })]
                : null,
            SubNodes = children.Length > 0 ? children : null
        };
    }

    private IEnumerable<BidibSimulationNode> GetChildren(ICollection<BiDiBNode> nodes, BiDiBNode parent)
    {
        return nodes
            .Where(node => IsOnSameLevel(parent.Address, node.Address))
            .Select(node => ToSimulationNode(node, nodes))
            .ToList();
    }

    private static bool IsOnSameLevel(byte[] parentAddress, byte[] childAddress)
    {
        if (parentAddress.GetArrayValue() == childAddress.GetArrayValue())
        {
            return false;
        }

        // Special case for root node (address [0]) - its children are single-byte addresses [1], [2], [3], etc.
        if (parentAddress.Length == 1 && parentAddress[0] == 0 && childAddress.Length == 1)
        {
            return true;
        }

        // Check if child is exactly one level deeper than parent
        if (childAddress.Length != parentAddress.Length + 1)
        {
            return false;
        }

        // Check if all parent address bytes match the beginning of child address
        for (int i = 0; i < parentAddress.Length; i++)
        {
            if (parentAddress[i] != childAddress[i])
            {
                return false;
            }
        }

        return true;
    }
}