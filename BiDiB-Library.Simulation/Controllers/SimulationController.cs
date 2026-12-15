using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Controllers;
using org.bidib.Net.Core.Controllers.Interfaces;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Services;

namespace org.bidib.Net.Simulation.Controllers;

public sealed class SimulationController : ConnectionController<ISimulationConfig>, ISimulationController
{
    private readonly ISimulationFileLoader simulationFileLoader;
    private readonly ISimulationSignalQualityControl signalQualityControl;
    private readonly ILogger<SimulationController> logger;
    private readonly ILogger rawLogger;

    private readonly IBiDiBInterfaceSimulator interfaceSimulator;
    private InterfaceConnectionState connectionState = InterfaceConnectionState.Disconnected;

    public SimulationController(
        IBiDiBMessageExtractor messageExtractor,
        ISimulationNodeFactory simulationNodeFactory,
        ISimulationFileLoader simulationFileLoader,
        ILoggerFactory loggerFactory)
        : this(messageExtractor, simulationNodeFactory, simulationFileLoader, loggerFactory, null)
    {
    }

    public SimulationController(
        IBiDiBMessageExtractor messageExtractor, 
        ISimulationNodeFactory simulationNodeFactory, 
        ISimulationFileLoader simulationFileLoader,
        ILoggerFactory loggerFactory,
        ISimulationSignalQualityControl signalQualityControl)
    {
        this.simulationFileLoader = simulationFileLoader;
        this.signalQualityControl = signalQualityControl;
        interfaceSimulator = new BiDiBInterfaceSimulator(
            messageExtractor, 
            simulationNodeFactory,
            loggerFactory)
        {
            DataReceived = HandleDataReceived
        };

        if (loggerFactory == null)
        {
            throw new ArgumentNullException(nameof(loggerFactory));
        }
            
        logger = loggerFactory.CreateLogger<SimulationController>();
        rawLogger = loggerFactory.CreateLogger(BiDiBConstants.LoggerContextRaw);
    }

    public override ConnectionStateInfo ConnectionState => new(connectionState, InterfaceConnectionType.SerialSimulation);
    
    public override string ConnectionName => simulationFileLoader.SimulationFilePath;

    public override void Initialize(ISimulationConfig config)
    {
        if (config == null)
        {
            return;
        }

        var simulationFilePath = config.SimulationFilePath;
        var sim = simulationFileLoader.Load(simulationFilePath);
        interfaceSimulator.Load(sim);

        var vehicleData = simulationFileLoader.LoadVehicleData(simulationFilePath);
        if (vehicleData != null)
        {
            interfaceSimulator.LoadVehicleData(vehicleData);
        }

        var vehicleTracks = simulationFileLoader.LoadVehicleTracks(simulationFilePath);
        if (vehicleTracks != null)
        {
            interfaceSimulator.LoadVehicleTracks(vehicleTracks);
        }

        signalQualityControl?.Attach(interfaceSimulator.SignalQualitySimulator);
    }

    public override bool SendMessage(byte[] messageBytes, int byteCount)
    {
        var realMessage = new byte[byteCount];
        Array.Copy(messageBytes, 0, realMessage, 0, byteCount);
        rawLogger.LogInformation(">>> si - {Data}",realMessage.GetDataString());
        interfaceSimulator.ProcessMessage(realMessage);
        return true;
    }

    public override Task<ConnectionStateInfo> OpenConnectionAsync()
    {
        return Task.Factory.StartNew(() =>
        {
            logger.LogDebug("Connection open requested, starting simulator");
            interfaceSimulator.Start();
            connectionState = InterfaceConnectionState.FullyConnected;
            return new ConnectionStateInfo(connectionState, InterfaceConnectionType.SerialSimulation);
        });
    }

    public override void Close()
    {
        logger.LogDebug("Connection close requested, stopping simulator");
        signalQualityControl?.Detach(interfaceSimulator.SignalQualitySimulator);
        interfaceSimulator.Stop();
        connectionState = InterfaceConnectionState.Disconnected;
    }

    private void HandleDataReceived(byte[] messageBytes)
    {
        rawLogger.LogInformation("<<< si - {Data}",messageBytes.GetDataString());
        ProcessReceivedData?.Invoke(messageBytes);
    }

    public void Dispose()
    {
        signalQualityControl?.Detach(interfaceSimulator.SignalQualitySimulator);
        interfaceSimulator.Dispose();
    }
}