using System;
using System.Collections.Generic;
using System.Threading;
using org.bidib.Net.Simulation.Models.VehicleData;

namespace org.bidib.Net.Simulation.Services;

/// <summary>
/// Simulates realistic RailCom signal quality per (node, port, vehicle) with:
/// - Configurable start quality resolved in precedence order:
///   1. Vehicle-specific port value
///   2. Global vehicle value
///   3. General port value from simulation file
///   4. Default 100 %
/// - Random-interval, random-strength degradation for both ports (affecting all vehicles on that port)
///   and vehicles (affecting all ports visited by that vehicle).
/// - Independent restoration via cleaning a port or vehicle.
/// </summary>
public sealed class SignalQualitySimulator : ISignalQualitySimulator
{
    public static int DefaultQuality => 100;

    private readonly Lock syncRoot = new();
    private readonly Random random;
    private readonly double portDegradationChance;
    private readonly double vehicleDegradationChance;
    private readonly int minDegradationStep;
    private readonly int maxDegradationStep;

    private readonly Dictionary<(string NodeAddress, int PortNumber), int> portStartQualities = [];
    private readonly Dictionary<ushort, int> vehicleStartQualities = [];
    private readonly Dictionary<(ushort VehicleAddress, string NodeAddress, int PortNumber), int> vehiclePortStartQualities = [];

    private readonly Dictionary<(string NodeAddress, int PortNumber), int> portDegradation = [];
    private readonly Dictionary<ushort, int> vehicleDegradation = [];

    public SignalQualitySimulator()
        : this(null, 0.12, 0.08, 1, 6)
    {
    }

    public SignalQualitySimulator(
        Random random,
        double portDegradationChance,
        double vehicleDegradationChance)
        : this(random, portDegradationChance, vehicleDegradationChance, 1, 6)
    {
    }

    public SignalQualitySimulator(
        Random random,
        double portDegradationChance,
        double vehicleDegradationChance,
        int minDegradationStep,
        int maxDegradationStep)
    {
        this.random = random ?? Random.Shared;
        this.portDegradationChance = Math.Clamp(portDegradationChance, 0.0, 1.0);
        this.vehicleDegradationChance = Math.Clamp(vehicleDegradationChance, 0.0, 1.0);
        this.minDegradationStep = Math.Max(1, minDegradationStep);
        this.maxDegradationStep = Math.Max(this.minDegradationStep, maxDegradationStep);
    }

    public void ConfigurePortStartQuality(string nodeAddress, int portNumber, int? signalQuality)
    {
        if (string.IsNullOrWhiteSpace(nodeAddress) || portNumber < 0)
        {
            return;
        }

        if (!IsValidQuality(signalQuality))
        {
            return;
        }

        var normalizedNode = NormalizeNodeAddress(nodeAddress);
        lock (syncRoot)
        {
            portStartQualities[(normalizedNode, portNumber)] = signalQuality ?? DefaultQuality;
        }
    }

    public void LoadVehicleData(VehicleDataConfig config)
    {
        if (config?.Vehicles == null)
        {
            return;
        }

        lock (syncRoot)
        {
            foreach (var vehicle in config.Vehicles)
            {
                LoadVehicleEntryUnsafe(vehicle);
            }
        }
    }

    private void LoadVehicleEntryUnsafe(VehicleDataDefinition vehicle)
    {
        if (vehicle == null || vehicle.Address == 0)
        {
            return;
        }

        if (IsValidQuality(vehicle.SignalQuality))
        {
            vehicleStartQualities[vehicle.Address] = vehicle.SignalQuality ?? DefaultQuality;
        }

        if (vehicle.FeedbackPorts == null)
        {
            return;
        }

        foreach (var port in vehicle.FeedbackPorts)
        {
            LoadVehiclePortUnsafe(vehicle.Address, port);
        }
    }

    private void LoadVehiclePortUnsafe(ushort vehicleAddress, VehicleFeedbackPortData port)
    {
        if (port == null || string.IsNullOrWhiteSpace(port.NodeAddress) || port.PortNumber < 0 || !IsValidQuality(port.SignalQuality))
        {
            return;
        }

        var normalizedNode = NormalizeNodeAddress(port.NodeAddress);
        vehiclePortStartQualities[(vehicleAddress, normalizedNode, port.PortNumber)] = port.SignalQuality ?? DefaultQuality;
    }

    public int ResolveInitialQuality(string nodeAddress, int portNumber, ushort vehicleAddress)
    {
        var normalizedNode = NormalizeNodeAddress(nodeAddress);

        lock (syncRoot)
        {
            return ResolveInitialQualityUnsafe(normalizedNode, portNumber, vehicleAddress);
        }
    }

    public int GetSignalQuality(string nodeAddress, int portNumber, ushort vehicleAddress)
    {
        return GetSignalQuality(nodeAddress, portNumber, vehicleAddress, true);
    }

    public int GetSignalQuality(string nodeAddress, int portNumber, ushort vehicleAddress, bool advanceDegradation)
    {
        var normalizedNode = NormalizeNodeAddress(nodeAddress);
        var portKey = (normalizedNode, portNumber);

        lock (syncRoot)
        {
            if (advanceDegradation)
            {
                MaybeDegradePortUnsafe(portKey);
                if (vehicleAddress > 0)
                {
                    MaybeDegradeVehicleUnsafe(vehicleAddress);
                }
            }

            var initial = ResolveInitialQualityUnsafe(normalizedNode, portNumber, vehicleAddress);
            var portPenalty = portDegradation.GetValueOrDefault(portKey);
            var vehiclePenalty = vehicleAddress > 0 ? vehicleDegradation.GetValueOrDefault(vehicleAddress) : 0;

            return Math.Clamp(initial - portPenalty - vehiclePenalty, 0, 100);
        }
    }

    public byte GetWireSignalQuality(string nodeAddress, int portNumber, ushort vehicleAddress)
    {
        return GetWireSignalQuality(nodeAddress, portNumber, vehicleAddress, true);
    }

    public byte GetWireSignalQuality(string nodeAddress, int portNumber, ushort vehicleAddress, bool advanceDegradation)
    {
        var quality = GetSignalQuality(nodeAddress, portNumber, vehicleAddress, advanceDegradation);
        return ToWireValue(quality);
    }

    public void DegradePort(string nodeAddress, int portNumber, int amount)
    {
        if (string.IsNullOrWhiteSpace(nodeAddress) || portNumber < 0 || amount <= 0)
        {
            return;
        }

        var portKey = (NormalizeNodeAddress(nodeAddress), portNumber);
        lock (syncRoot)
        {
            var current = portDegradation.GetValueOrDefault(portKey);
            portDegradation[portKey] = Math.Clamp(current + amount, 0, 100);
        }
    }

    public void DegradeVehicle(ushort vehicleAddress, int amount)
    {
        if (vehicleAddress == 0 || amount <= 0)
        {
            return;
        }

        lock (syncRoot)
        {
            var current = vehicleDegradation.GetValueOrDefault(vehicleAddress);
            vehicleDegradation[vehicleAddress] = Math.Clamp(current + amount, 0, 100);
        }
    }

    public void CleanPort(string nodeAddress, int portNumber)
    {
        if (string.IsNullOrWhiteSpace(nodeAddress) || portNumber < 0)
        {
            return;
        }

        var normalizedNode = NormalizeNodeAddress(nodeAddress);
        var portKey = (normalizedNode, portNumber);
        lock (syncRoot)
        {
            portDegradation[portKey] = 0;
            portStartQualities[portKey] = DefaultQuality;

            // Also reset any vehicle-specific port overrides for this cleaned port to clean state
            var matchingKeys = new List<(ushort, string, int)>();
            foreach (var key in vehiclePortStartQualities.Keys)
            {
                if (key.NodeAddress == normalizedNode && key.PortNumber == portNumber)
                {
                    matchingKeys.Add(key);
                }
            }

            foreach (var key in matchingKeys)
            {
                vehiclePortStartQualities.Remove(key);
            }
        }
    }

    public void CleanVehicle(ushort vehicleAddress)
    {
        if (vehicleAddress == 0)
        {
            return;
        }

        lock (syncRoot)
        {
            vehicleDegradation[vehicleAddress] = 0;
            vehicleStartQualities[vehicleAddress] = DefaultQuality;

            var matchingKeys = new List<(ushort, string, int)>();
            foreach (var key in vehiclePortStartQualities.Keys)
            {
                if (key.VehicleAddress == vehicleAddress)
                {
                    matchingKeys.Add(key);
                }
            }

            foreach (var key in matchingKeys)
            {
                vehiclePortStartQualities.Remove(key);
            }
        }
    }

    public static byte ToWireValue(int qualityPercent)
    {
        return (byte)(100 - Math.Clamp(qualityPercent, 0, 100));
    }

    public static string NormalizeNodeAddress(string nodeAddress)
    {
        if (string.IsNullOrWhiteSpace(nodeAddress))
        {
            return "0";
        }

        var trimmed = nodeAddress.Trim();
        // Normalize trailing ".0" segments if any, e.g. "1.0.0.0" -> "1"
        var parts = trimmed.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var end = parts.Length;
        while (end > 1 && parts[end - 1] == "0")
        {
            end--;
        }

        return string.Join('.', parts, 0, end);
    }

    private int ResolveInitialQualityUnsafe(string normalizedNode, int portNumber, ushort vehicleAddress)
    {
        if (vehicleAddress > 0 && vehiclePortStartQualities.TryGetValue((vehicleAddress, normalizedNode, portNumber), out var vehiclePortQuality))
        {
            return vehiclePortQuality;
        }

        if (vehicleAddress > 0 && vehicleStartQualities.TryGetValue(vehicleAddress, out var vehicleQuality))
        {
            return vehicleQuality;
        }

        if (portStartQualities.TryGetValue((normalizedNode, portNumber), out var portQuality))
        {
            return portQuality;
        }

        return DefaultQuality;
    }

    private void MaybeDegradePortUnsafe((string NodeAddress, int PortNumber) portKey)
    {
        if (portDegradationChance <= 0 || random.NextDouble() >= portDegradationChance)
        {
            return;
        }

        var step = random.Next(minDegradationStep, maxDegradationStep + 1);
        var current = portDegradation.GetValueOrDefault(portKey);
        portDegradation[portKey] = Math.Clamp(current + step, 0, 100);
    }

    private void MaybeDegradeVehicleUnsafe(ushort vehicleAddress)
    {
        if (vehicleDegradationChance <= 0 || random.NextDouble() >= vehicleDegradationChance)
        {
            return;
        }

        var step = random.Next(minDegradationStep, maxDegradationStep + 1);
        var current = vehicleDegradation.GetValueOrDefault(vehicleAddress);
        vehicleDegradation[vehicleAddress] = Math.Clamp(current + step, 0, 100);
    }

    private static bool IsValidQuality(int? value) => value is >= 0 and <= 100;
}

public sealed class SimulationSignalQualityControl : ISimulationSignalQualityControl
{
    private readonly Lock syncRoot = new();
    private ISignalQualitySimulator activeSimulator;

    public void Attach(ISignalQualitySimulator simulator)
    {
        lock (syncRoot)
        {
            activeSimulator = simulator;
        }
    }

    public void Detach(ISignalQualitySimulator simulator)
    {
        lock (syncRoot)
        {
            if (ReferenceEquals(activeSimulator, simulator))
            {
                activeSimulator = null;
            }
        }
    }

    public bool CleanPort(string nodeAddress, int portNumber)
    {
        ISignalQualitySimulator simulator;
        lock (syncRoot)
        {
            simulator = activeSimulator;
        }

        if (simulator == null)
        {
            return false;
        }

        simulator.CleanPort(nodeAddress, portNumber);
        return true;
    }

    public bool CleanVehicle(ushort vehicleAddress)
    {
        ISignalQualitySimulator simulator;
        lock (syncRoot)
        {
            simulator = activeSimulator;
        }

        if (simulator == null)
        {
            return false;
        }

        simulator.CleanVehicle(vehicleAddress);
        return true;
    }
}
