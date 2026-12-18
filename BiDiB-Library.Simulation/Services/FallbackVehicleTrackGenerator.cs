using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Models.BiDiB.Extensions;
using org.bidib.Net.Simulation.Models.Nodes;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

public static class FallbackVehicleTrackGenerator
{
    public static int DefaultVehicleCount => 10;

    private const ushort FirstVehicleAddress = 1;
    private const int MinRouteLength = 6;
    private const int MaxRouteLength = 12;

    public static VehicleTrackConfig Generate(IEnumerable<SimulationNode> nodes)
    {
        return GenerateMissing(nodes, [], DefaultVehicleCount, null);
    }

    public static VehicleTrackConfig Generate(IEnumerable<SimulationNode> nodes, Random random)
    {
        return GenerateMissing(nodes, [], DefaultVehicleCount, random);
    }

    public static VehicleTrackConfig GenerateMissing(
        IEnumerable<SimulationNode> nodes,
        IReadOnlyCollection<ushort> existingAddresses,
        int targetVehicleCount)
    {
        return GenerateMissing(nodes, existingAddresses, targetVehicleCount, null);
    }

    public static VehicleTrackConfig GenerateMissing(
        IEnumerable<SimulationNode> nodes,
        IReadOnlyCollection<ushort> existingAddresses,
        int targetVehicleCount,
        Random random)
    {
        if (nodes == null || targetVehicleCount <= 0)
        {
            return new VehicleTrackConfig { Vehicles = [] };
        }

        var existing = existingAddresses != null ? new HashSet<ushort>(existingAddresses) : [];
        var missingCount = targetVehicleCount - existing.Count;
        if (missingCount <= 0)
        {
            return new VehicleTrackConfig { Vehicles = [] };
        }

        var availablePorts = CollectFeedbackPorts(nodes);
        if (availablePorts.Count == 0)
        {
            return new VehicleTrackConfig { Vehicles = [] };
        }

        Func<int, int, int> nextInt = random != null ? random.Next : RandomNumberGenerator.GetInt32;
        var vehicles = new List<VehicleDefinition>(missingCount);
        var address = FirstVehicleAddress;

        while (vehicles.Count < missingCount)
        {
            if (existing.Contains(address))
            {
                address++;
                continue;
            }

            var routeLength = Math.Min(availablePorts.Count, nextInt(MinRouteLength, MaxRouteLength + 1));
            var track = SelectCyclicRoute(availablePorts, routeLength, nextInt);
            vehicles.Add(new VehicleDefinition
            {
                Address = address,
                Track = track
            });
            address++;
        }

        return new VehicleTrackConfig { Vehicles = [.. vehicles] };
    }

    private static List<TrackSegment> CollectFeedbackPorts(IEnumerable<SimulationNode> nodes)
    {
        var ports = new List<TrackSegment>();

        foreach (var node in nodes.Where(n => n != null).OrderBy(n => n.GetAddress()))
        {
            var nodeAddress = string.Join('.', node.Address ?? [0]);

            if (node.FeedbackPorts is { Length: > 0 })
            {
                foreach (var port in node.FeedbackPorts.OrderBy(p => p.Number))
                {
                    ports.Add(new TrackSegment { NodeAddress = nodeAddress, PortNumber = port.Number });
                }

                continue;
            }

            var bmSize = node.GetFeature(BiDiBFeature.FEATURE_BM_SIZE)?.Value ?? 0;
            for (var portNumber = 0; portNumber < bmSize; portNumber++)
            {
                ports.Add(new TrackSegment { NodeAddress = nodeAddress, PortNumber = portNumber });
            }
        }

        return ports;
    }

    private static TrackSegment[] SelectCyclicRoute(List<TrackSegment> availablePorts, int routeLength, Func<int, int, int> nextInt)
    {
        var indices = Enumerable.Range(0, availablePorts.Count).ToArray();
        var route = new TrackSegment[routeLength];

        for (var i = 0; i < routeLength; i++)
        {
            var swapIndex = nextInt(i, indices.Length);
            (indices[i], indices[swapIndex]) = (indices[swapIndex], indices[i]);
            var source = availablePorts[indices[i]];
            route[i] = new TrackSegment
            {
                NodeAddress = source.NodeAddress,
                PortNumber = source.PortNumber
            };
        }

        return route;
    }
}
