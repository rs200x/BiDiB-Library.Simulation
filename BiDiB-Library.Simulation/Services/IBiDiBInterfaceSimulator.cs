using System;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

public interface IBiDiBInterfaceSimulator : IDisposable
{
    void ProcessMessage(byte[] messageBytes);

    void Load(SimulationDefinition3 simulationDefinition);

    void LoadVehicleTracks(VehicleTrackConfig vehicleTrackConfig);

    void Start();

    void Stop();

    Action<byte[]> DataReceived { get; set; }
}