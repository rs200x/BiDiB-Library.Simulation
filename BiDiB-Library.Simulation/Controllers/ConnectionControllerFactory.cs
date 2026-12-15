using System.ComponentModel.Composition;
using Microsoft.Extensions.Logging;
using org.bidib.Net.Core.Controllers.Interfaces;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Simulation.Services;

namespace org.bidib.Net.Simulation.Controllers;

[Export(typeof(IConnectionControllerFactory))]
[PartCreationPolicy(CreationPolicy.NonShared)]
public class ConnectionControllerFactory : IConnectionControllerFactory
{
    private readonly IBiDiBMessageExtractor messageExtractor;
    private readonly ISimulationNodeFactory simulationNodeFactory;
    private readonly ISimulationFileLoader simulationFileLoader;
    private readonly ILoggerFactory loggerFactory;
    private readonly ISimulationSignalQualityControl signalQualityControl;

    public ConnectionControllerFactory(
        IBiDiBMessageExtractor messageExtractor,
        ISimulationNodeFactory simulationNodeFactory,
        ISimulationFileLoader simulationFileLoader,
        ILoggerFactory loggerFactory)
        : this(messageExtractor, simulationNodeFactory, simulationFileLoader, loggerFactory, null)
    {
    }

    [ImportingConstructor]
    public ConnectionControllerFactory(
        IBiDiBMessageExtractor messageExtractor, 
        ISimulationNodeFactory simulationNodeFactory, 
        ISimulationFileLoader simulationFileLoader,
        ILoggerFactory loggerFactory,
        ISimulationSignalQualityControl signalQualityControl)
    {
        this.messageExtractor = messageExtractor;
        this.simulationNodeFactory = simulationNodeFactory;
        this.simulationFileLoader = simulationFileLoader;
        this.loggerFactory = loggerFactory;
        this.signalQualityControl = signalQualityControl;
    }

    /// <inheritdoc />
    public InterfaceConnectionType ConnectionType => InterfaceConnectionType.SerialSimulation;

    /// <inheritdoc />
    public IConnectionController GetController(IConnectionConfig connectionConfig)
    {
        var controller = new SimulationController(messageExtractor, simulationNodeFactory, simulationFileLoader, loggerFactory, signalQualityControl);
        controller.Initialize(connectionConfig as ISimulationConfig);

        return controller;
    }
}