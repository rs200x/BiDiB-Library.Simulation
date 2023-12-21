using System;
using org.bidib.Net.Simulation.Models.Definition;

namespace org.bidib.Net.Simulation.Services;

public interface IBiDiBInterfaceSimulator : IDisposable
{
    void ProcessMessage(byte[] messageBytes);

    void Load(SimulationDefinition simulationDefinition);

    void Start();

    void Stop();

    Action<byte[]> DataReceived { get; set; }
}