using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using Microsoft.Extensions.Logging;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Simulation.Models.Nodes;
using Node = org.bidib.Net.Simulation.Models.Definition.Node;

namespace org.bidib.Net.Simulation.Services;

[Export(typeof(ISimulationNodeFactory))]
[PartCreationPolicy(CreationPolicy.Shared)]
public class SimulationNodeFactory : ISimulationNodeFactory
{
    private readonly ILogger<SimulationNodeFactory> logger;

    [ImportingConstructor]
    public SimulationNodeFactory(ILogger<SimulationNodeFactory> logger)
    {
        this.logger = logger;
    }

    public SimulationNode Create(Node node, Action<byte[]> addResponse)
    {
        if (node == null)
        {
            return null;
        }

        var simNode = node.ManufacturerId switch
        {
            13 => GetOpenDccNode(node),
            62 => GetTamsNode(node),
            251 => GetFichtelbahnNode(node),
            _ => new SimulationNode()
        };

        simNode.Address = node.GetAddress();
        simNode.UniqueId = node.UniqueIdLong;
        simNode.ProtocolVersion = node.ProtocolVersion;
        simNode.SoftwareVersion = node.SoftwareVersion;
        simNode.ProductName = node.ProductName;
        simNode.UserName = node.UserName;

        simNode.Initialize(addResponse);

        SetFeatureValues(simNode, node);

        simNode.Start();
        return simNode;
    }

    private static SimulationNode GetOpenDccNode(Node node)
    {
        switch (node.ProductId)
        {
            case 110:
            case 111:
            case 112:
            case 119:
            case 125:
            case 131:
            case 147: return new BootLoaderNode();
            case 103: return new GbmBoostNode();
            case 104:
            case 132: return new GbmBoostMaster();
            case 114: return new OneHub();

            case 120:
            {
                return new StepControl();
            }
            case 124:
            {
                return new S88TleNode();
            }
            case 32770: return new RfBasisNode();
            default: return new SimulationNode();
        }
    }
    
    private static SimulationNode GetTamsNode(Node node)
    {
        return node.ProductId == 1 
            ? new BootLoaderNode() 
            : new SimulationNode();
    }
    
    private static SimulationNode GetFichtelbahnNode(Node node)
    {
        return node.ProductId switch
        {
            117 => new ReadyBoostNode(),
            302 => new RfBasisNode(),
            _ => new SimulationNode()
        };
    }

    private void SetFeatureValues(Net.Core.Models.BiDiB.Node simNode, Node node)
    {
        var features = simNode.Features?.ToList() ?? new List<Feature>();

        if (node.Features != null)
        {
            foreach (var featureDef in node.Features)
            {
                if (!Enum.TryParse(featureDef.Type, out BiDiBFeature featureType))
                {
                    logger.LogWarning("Feature {Type} is not known!", featureDef.Type);
                    continue;
                }

                var feature = features.Find(x => x.FeatureType == featureType);
                if (feature == null)
                {
                    feature = new Feature { FeatureId = (byte)featureType };
                    features.Add(feature);
                }

                feature.Value = Convert.ToByte(featureDef.Value);
            }
        }

        simNode.Features = [..features];
    }
}