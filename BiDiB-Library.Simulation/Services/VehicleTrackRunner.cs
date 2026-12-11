using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.Nodes;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

internal sealed class VehicleTrackRunner
{
    private readonly VehicleDefinition vehicle;
    private readonly Func<int, SimulationNode> nodeResolver;
    private readonly ILogger logger;
    private CancellationTokenSource cts;

    public VehicleTrackRunner(VehicleDefinition vehicle, Func<int, SimulationNode> nodeResolver, ILogger logger)
    {
        this.vehicle = vehicle;
        this.nodeResolver = nodeResolver;
        this.logger = logger;
    }

    public void Start()
    {
        cts = new CancellationTokenSource();
        Task.Factory.StartNew(() => RunAsync(cts.Token), cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public void Stop()
    {
        cts?.Cancel();
    }

    private async Task RunAsync(CancellationToken ct)
    {
        if (vehicle.Track == null || vehicle.Track.Length == 0)
        {
            logger.LogWarning("Vehicle {Address}: track is empty, runner will not start", vehicle.Address);
            return;
        }

        logger.LogInformation("Vehicle {Address}: starting track simulation with {SegmentCount} segments", vehicle.Address, vehicle.Track.Length);

        var currentIndex = 0;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var segment = vehicle.Track[currentIndex];
                var nodeKey = ParseNodeAddress(segment.NodeAddress);
                var node = nodeResolver(nodeKey);

                if (node == null)
                {
                    logger.LogDebug("Vehicle {Address}: node '{NodeAddress}' not found, skipping segment", vehicle.Address, segment.NodeAddress);
                    currentIndex = (currentIndex + 1) % vehicle.Track.Length;
                    continue;
                }

                if (!node.IsDccEnabled)
                {
                    await Task.Delay(500, ct).ConfigureAwait(false);
                    continue;
                }

                var port = node.FeedbackPorts?.FirstOrDefault(p => p.Number == segment.PortNumber);
                if (port == null)
                {
                    logger.LogDebug("Vehicle {Address}: port {Port} not found on node '{NodeAddress}', skipping", vehicle.Address, segment.PortNumber, segment.NodeAddress);
                    currentIndex = (currentIndex + 1) % vehicle.Track.Length;
                    continue;
                }

                node.ApplyVehicleOccupied(segment.PortNumber, vehicle.Address);
                logger.LogDebug("Vehicle {Address}: OCC node '{NodeAddress}' port {Port}", vehicle.Address, segment.NodeAddress, segment.PortNumber);

                var minMs = Math.Max(1, vehicle.MinDwellSeconds) * 1000;
                var maxMs = Math.Max(minMs + 1, vehicle.MaxDwellSeconds * 1000);
                var dwellMs = StaticRandom.Instance.Next(minMs, maxMs);
                var speed = (short)StaticRandom.Instance.Next(20, 120);

                var elapsed = 0;
                const int dynInterval = 1000;

                while (elapsed < dwellMs && !ct.IsCancellationRequested)
                {
                    var waitMs = Math.Min(dynInterval, dwellMs - elapsed);
                    await Task.Delay(waitMs, ct).ConfigureAwait(false);
                    elapsed += waitMs;

                    if (!ct.IsCancellationRequested && node.IsDccEnabled)
                    {
                        // Slightly vary speed each interval to simulate acceleration/deceleration
                        speed = (short)Math.Clamp(speed + StaticRandom.Instance.Next(-5, 6), 10, 126);
                        node.SendVehicleDynState(segment.PortNumber, vehicle.Address, speed);
                        node.SendVehicleSignalQuality(segment.PortNumber, vehicle.Address);
                        node.SendVehicleSpeed(vehicle.Address, (byte)speed);
                    }
                }

                if (!ct.IsCancellationRequested)
                {
                    node.ApplyVehicleFree(segment.PortNumber);
                    logger.LogDebug("Vehicle {Address}: FREE node '{NodeAddress}' port {Port}", vehicle.Address, segment.NodeAddress, segment.PortNumber);
                    currentIndex = (currentIndex + 1) % vehicle.Track.Length;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Vehicle {Address}: unexpected error in track runner", vehicle.Address);
                await Task.Delay(1000, ct).ConfigureAwait(false);
            }
        }

        logger.LogInformation("Vehicle {Address}: track simulation stopped", vehicle.Address);
    }

    private static int ParseNodeAddress(string nodeAddress)
    {
        return nodeAddress.Split('.').Select(byte.Parse).ToArray().GetArrayValue();
    }
}
