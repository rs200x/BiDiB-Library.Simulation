using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

public interface ISimulationFileLoader
{
    string SimulationFilePath { get; }
    
    SimulationDefinition Load(string filePath);

    VehicleTrackConfig LoadVehicleTracks(string simulationFilePath);
}