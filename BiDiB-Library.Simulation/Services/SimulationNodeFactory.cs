using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using Microsoft.Extensions.Logging;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Models.BiDiB.Extensions;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.Nodes;
using BidibSimulationNode = org.bidib.Net.Simulation.Models.Definition.BidibSimulationNode;

namespace org.bidib.Net.Simulation.Services;

[Export(typeof(ISimulationNodeFactory))]
[PartCreationPolicy(CreationPolicy.Shared)]
[method: ImportingConstructor]
public class SimulationNodeFactory(ILogger<SimulationNodeFactory> logger) : ISimulationNodeFactory
{
    public SimulationNode Create(BidibSimulationNode node, Action<byte[]> addResponse)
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

        simNode.Address = node.Address.Split('.').Select(byte.Parse).ToArray();
        simNode.UniqueId = node.UniqueId;
        simNode.ProtocolVersion = node.Protocol;
        simNode.SoftwareVersion = node.FirmwareRelease;
        simNode.ProductName = node.ProductName;
        simNode.UserName = node.UserName;

        simNode.Initialize(addResponse);

        SetFeatureValues(simNode, node);
        SetPorts(simNode, node);
        SetFeedbackPorts(simNode, node);
        SetMacros(simNode, node);
        SetAccessories(simNode, node);

        simNode.Start();
        return simNode;
    }
    

    private static SimulationNode GetOpenDccNode(BidibSimulationNode node)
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

    private static SimulationNode GetTamsNode(BidibSimulationNode node)
    {
        switch (node.ProductId)
        {
            case 1: return new BootLoaderNode();
            case 146: return new GbmBoostNode();
            case 160: return new GbmBoostMaster();
            default: return new SimulationNode();
        }
    }

    private static SimulationNode GetFichtelbahnNode(BidibSimulationNode node)
    {
        return node.ProductId switch
        {
            117 => new ReadyBoostNode(),
            302 => new RfBasisNode(),
            _ => new SimulationNode()
        };
    }

    private void SetFeatureValues(Node simNode, BidibSimulationNode node)
    {
        var features = simNode.Features?.ToList() ?? [];

        if (node.Features is { Length: > 0 })
        {
            features = []; // just take features from definition
            foreach (var f in node.Features)
            {
                var featureType = (BiDiBFeature)f.FeatureId;
                if (!Enum.IsDefined(typeof(BiDiBFeature), f.FeatureId))
                {
                    logger.LogWarning("Feature id {Id} is not known!", f.FeatureId);
                    continue;
                }

                var existing = features.Find(x => x.FeatureType == featureType);
                if (existing == null)
                {
                    existing = new Feature { FeatureId = f.FeatureId };
                    features.Add(existing);
                }

                existing.Value = f.Value;
            }
        }

        simNode.Features = [.. features];
    }

    private static void SetPorts(Node simNode, Node node)
    {
        simNode.Ports = node.Ports;
    }

    private static void SetFeedbackPorts(Node simNode, Node node)
    {
        if (node.FeedbackPorts is { Length: > 0 })
        {
            simNode.FeedbackPorts = node.FeedbackPorts;
        }
    }

    private static void SetMacros(Node simNode, Node node)
    {
        var macroFeature = simNode.GetFeature(BiDiBFeature.FEATURE_CTRL_MAC_COUNT);

        if (macroFeature == null)
        {
            return;
        }
        
        if(node.Macros is { Length: > 0 })
        {
            simNode.Macros = node.Macros;
            return;
        }

        var macros = new List<Macro>();
        for (var i = 0; i < macroFeature.Value; i++)
        {
            macros.Add(new Macro
            {
                Number = i,
                MacroParameters = [
                    new MacroParameterSlowdown { Speed = 1 },
                    new MacroParameterRepeat { Repetitions = 1 },
                    new MacroParameterClockStart ()
                ]
            });
        }

        simNode.Macros = [..macros];
    }
    
    private void SetAccessories(SimulationNode simNode, BidibSimulationNode node)
    {
        var accessoryFeature = simNode.GetFeature(BiDiBFeature.FEATURE_ACCESSORY_COUNT);

        if (accessoryFeature == null)
        {
            return;
        }

        if(node.Accessories is { Length: > 0 })
        {
            simNode.Accessories = node.Accessories;
            return;
        }
        
        var accessories = new List<Accessory>();
        for (byte i = 0; i < accessoryFeature.Value; i++)
        {
            var aspectCount = StaticRandom.Instance.Next(0, 5);

            var aspects = new List<Aspect>();
            for (int a = 0; a <= aspectCount; a++)
            {
                aspects.Add(new Aspect { Number = a });
            }

            var accessory = new Accessory
            {
                Number = i,
                ExecutionState = AccessoryExecutionState.Idle,
                ActiveAspect = 0,
                Aspects = aspects.ToArray(),
            };

            accessories.Add(accessory);
        }

        simNode.Accessories = [.. accessories];
    }
}