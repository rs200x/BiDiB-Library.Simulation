using System;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.VehicleData;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

public interface IBiDiBInterfaceSimulator : IDisposable
{
    ISignalQualitySimulator SignalQualitySimulator { get; }

    void ProcessMessage(byte[] messageBytes);

    void Load(SimulationDefinition3 simulationDefinition);

    void LoadVehicleTracks(VehicleTrackConfig vehicleTrackConfig);

    void LoadVehicleData(VehicleDataConfig vehicleDataConfig);

    void Start();

    void Stop();

    Action<byte[]> DataReceived { get; set; }
}