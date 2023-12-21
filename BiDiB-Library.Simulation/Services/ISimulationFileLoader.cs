using org.bidib.Net.Simulation.Models.Definition;

namespace org.bidib.Net.Simulation.Services;

public interface ISimulationFileLoader
{
    string SimulationFilePath { get; }
    
    SimulationDefinition Load(string filePath);
}