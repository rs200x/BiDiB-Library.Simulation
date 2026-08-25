using System;
using org.bidib.Net.Simulation.Models.Definition;

namespace org.bidib.Net.Simulation.Services;

internal static class BidibSimulationMapper
{
    public static SimulationDefinition Map(SimulationDefinition3 bidibSimulation)
    {
        if (bidibSimulation?.BidibNodes == null || bidibSimulation.BidibNodes.Length == 0)
            return null;

        // First bidibNode is the master/interface (address="0")
        var masterNode = bidibSimulation.BidibNodes[0];
        var master = (Master)MapNode(masterNode, isMaster: true);
        return new SimulationDefinition { Master = master };
    }

    private static Node MapNode(BidibSimulationNode src, bool isMaster = false)
    {
        var subNodeElements = src.SubNodes?.BidibNodes ?? [];

        Node node;
        if (isMaster)
        {
            node = new Master { Nodes = MapSubNodes(subNodeElements) };
        }
        else if (subNodeElements.Length > 0)
        {
            node = new Hub { Nodes = MapSubNodes(subNodeElements) };
        }
        else
        {
            node = new Node();
        }

        node.Address = src.Address;
        node.ClassName = src.ClassName;
        node.UserName = src.UserName;
        node.ProductName = src.ProductName;
        node.AutoAddFeature = src.AutoAddFeature;
        node.ProtocolVersion = src.Protocol ?? "0.5";
        node.SoftwareVersion = src.FirmwareRelease ?? "0.0.1";
        node.UniqueIdString = UniqueIdLongToHex(src.UniqueId);

        if (src.Features is { Length: > 0 })
        {
            node.Features = Array.ConvertAll(src.Features, f => new FeatureType
            {
                Type = f.FeatureId.ToString(),
                Value = f.Value
            });
        }

        if (src.ConfigurationVariables is { Length: > 0 })
        {
            node.CVs = Array.ConvertAll(src.ConfigurationVariables, cv => new Cv
            {
                Number = cv.Name,
                Value = cv.Value
            });
        }

        return node;
    }

    private static Node[] MapSubNodes(BidibSimulationNode[] nodes)
    {
        var result = new Node[nodes.Length];
        for (var i = 0; i < nodes.Length; i++)
            result[i] = MapNode(nodes[i]);
        return result;
    }

    /// <summary>
    /// Converts a BiDiB uniqueId stored as int64 to the 7-byte big-endian hex string
    /// expected by the legacy Node model.
    /// BiDiB uniqueId: byte[0]=classId, byte[1]=classIdExtended, byte[2]=manufacturerId,
    /// byte[3..6]=productId (lower 16 bits) + serial. The long stores byte[0] as MSB.
    /// </summary>
    private static string UniqueIdLongToHex(long uniqueIdLong)
    {
        var bytes = new byte[7];
        for (var i = 0; i < 7; i++)
            bytes[i] = (byte)(uniqueIdLong >> ((6 - i) * 8));
        return Convert.ToHexString(bytes);
    }
}