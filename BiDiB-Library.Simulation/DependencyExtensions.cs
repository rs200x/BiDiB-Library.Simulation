using Microsoft.Extensions.DependencyInjection;
using org.bidib.Net.Core.Controllers.Interfaces;
using org.bidib.Net.Simulation.Controllers;
using org.bidib.Net.Simulation.Services;

namespace org.bidib.Net.Simulation;

public static class DependencyExtensions
{
    public static void AddBiDiBSimulation(this IServiceCollection services)
    {
        services.AddSingleton<ISimulationFileLoader, SimulationFileLoader>();
        services.AddSingleton<ISimulationSignalQualityControl, SimulationSignalQualityControl>();
        services.AddSingleton<IConnectionControllerFactory, ConnectionControllerFactory>();
        services.AddSingleton<ISimulationNodeFactory, SimulationNodeFactory>();
        services.AddTransient<IBiDiBInterfaceSimulator, BiDiBInterfaceSimulator>();
    }
}