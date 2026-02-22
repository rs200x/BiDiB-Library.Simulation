using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using org.bidib.Net.Core.Models;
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
    public void Export(ICollection<BiDiBNode> nodes, string filePath)
    {
        var root = nodes.FirstOrDefault(x => x.GetAddress() == 0);

        if (root == null)
        {
            // write log
            return;
        }

        var master = GetNode<Master>(root, [.. nodes]);

        var definition = new SimulationDefinition
        {
            Master = master
        };

        var result = jsonService.SaveToFile(definition, filePath);

        if (!result)
        {
            // write log
        }
    }

    private TNode GetNode<TNode>(BiDiBNode node, ICollection<BiDiBNode> nodes) where TNode : Node, new()
    {
        var simNode = new TNode
        {
            Address = node.Address.Last().ToString(CultureInfo.InvariantCulture),
            SoftwareVersion = node.SoftwareVersionString,
            ProtocolVersion = node.ProtocolVersionString,
            UserName = node.FullUserName,
            UniqueIdString = string.Join("", node.UniqueIdBytes.Select(x => $"{x:X2}")),
            Features = [.. node.Features.Select(x => new FeatureType
            {
                Type = x.FeatureType.ToString(),
                Value = x.Value

            })],
        };

        if (simNode is IHasSubNodes withSubNodes)
        {
            withSubNodes.Nodes = [.. GetChildren(nodes, node)];
        }

        return simNode;
    }

    private IEnumerable<Node> GetChildren(ICollection<BiDiBNode> nodes, BiDiBNode parent)
    {
        return (from node in nodes where IsOnSameLevel(parent.Address, node.Address) select ToNode(node)).ToList();

        Node ToNode(BiDiBNode node) => node.HasSubNodesFunctions ? GetNode<Hub>(node, nodes) : GetNode<Node>(node, nodes);
    }

    private static bool HasChildren(ICollection<BiDiBNode> nodes, BiDiBNode parent)
    {
        return nodes.Any(node => IsOnSameLevel(parent.Address, node.Address));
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