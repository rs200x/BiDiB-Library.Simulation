using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.Nodes;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

internal sealed class VehicleTrackRunner : IDisposable
{
    private readonly VehicleDefinition vehicle;
    private readonly Func<int, SimulationNode> nodeResolver;
    private readonly ILogger logger;
    private CancellationTokenSource cts;

    internal VehicleTrackRunner(VehicleDefinition vehicle, Func<int, SimulationNode> nodeResolver, ILogger logger)
    {
        this.vehicle = vehicle;
        this.nodeResolver = nodeResolver;
        this.logger = logger;
    }

    internal void Start()
    {
        cts?.Dispose();
        cts = new CancellationTokenSource();
        var token = cts.Token;
        Task.Factory.StartNew(() => RunAsync(token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    internal void Stop()
    {
        cts?.Cancel();
    }

    public void Dispose()
    {
        cts?.Cancel();
        cts?.Dispose();
        cts = null;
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

        try
        {
            while (!ct.IsCancellationRequested)
            {
                currentIndex = await StepAsync(currentIndex, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when Stop or Dispose cancels the runner
        }

        logger.LogInformation("Vehicle {Address}: track simulation stopped", vehicle.Address);
    }

    private async Task<int> StepAsync(int currentIndex, CancellationToken ct)
    {
        try
        {
            var segment = vehicle.Track[currentIndex];
            var node = nodeResolver(ParseNodeAddress(segment.NodeAddress));

            if (node == null)
            {
                logger.LogDebug("Vehicle {Address}: node '{NodeAddress}' not found, skipping segment", vehicle.Address, segment.NodeAddress);
                return (currentIndex + 1) % vehicle.Track.Length;
            }

            if (!node.IsDccEnabled)
            {
                await Task.Delay(500, ct).ConfigureAwait(false);
                return currentIndex;
            }

            var port = node.FeedbackPorts != null
                ? Array.Find(node.FeedbackPorts, p => p.Number == segment.PortNumber)
                : null;
            if (port == null)
            {
                logger.LogDebug("Vehicle {Address}: port {Port} not found on node '{NodeAddress}', skipping", vehicle.Address, segment.PortNumber, segment.NodeAddress);
                return (currentIndex + 1) % vehicle.Track.Length;
            }

            await DwellOnSegmentAsync(node, segment, ct).ConfigureAwait(false);
            return (currentIndex + 1) % vehicle.Track.Length;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Vehicle {Address}: unexpected error in track runner", vehicle.Address);
            await Task.Delay(1000, ct).ConfigureAwait(false);
            return currentIndex;
        }
    }

    private async Task DwellOnSegmentAsync(SimulationNode node, TrackSegment segment, CancellationToken ct)
    {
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
            speed = UpdateVehicleMotionIfEnabled(node, segment, speed, ct);
        }

        if (!ct.IsCancellationRequested)
        {
            node.ApplyVehicleFree(segment.PortNumber);
            logger.LogDebug("Vehicle {Address}: FREE node '{NodeAddress}' port {Port}", vehicle.Address, segment.NodeAddress, segment.PortNumber);
        }
    }

    private short UpdateVehicleMotionIfEnabled(SimulationNode node, TrackSegment segment, short speed, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || !node.IsDccEnabled)
        {
            return speed;
        }

        // Slightly vary speed each interval to simulate acceleration/deceleration
        var updatedSpeed = (short)Math.Clamp(speed + StaticRandom.Instance.Next(-5, 6), 10, 126);
        node.SendVehicleDynState(segment.PortNumber, vehicle.Address, updatedSpeed);
        node.SendVehicleSignalQuality(segment.PortNumber, vehicle.Address);
        node.SendVehicleSpeed(vehicle.Address, (byte)updatedSpeed);
        return updatedSpeed;
    }

    private static int ParseNodeAddress(string nodeAddress)
    {
        return nodeAddress.Split('.').Select(byte.Parse).ToArray().GetArrayValue();
    }
}
