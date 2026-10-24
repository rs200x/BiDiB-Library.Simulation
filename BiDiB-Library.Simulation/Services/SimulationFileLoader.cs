using System;
using System.ComponentModel.Composition;
using System.IO;
using Microsoft.Extensions.Logging;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Models.Xml;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

[Export(typeof(ISimulationFileLoader))]
[PartCreationPolicy(CreationPolicy.Shared)]
public class SimulationFileLoader : ISimulationFileLoader
{
    private readonly IIoService ioService;
    private readonly IXmlService xmlService;
    private readonly IJsonService jsonService;
    private readonly ILogger<SimulationFileLoader> logger;
    private readonly string defaultSimulationFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".bidib", "data", "simulation", "simulation.xml");
    private readonly string simulationSchemaFilePath = AppDomain.CurrentDomain.BaseDirectory + "data\\Schema\\simulation.xsd";
    
    [ImportingConstructor]
    public SimulationFileLoader(
        IIoService ioService, 
        IXmlService xmlService,
        IJsonService jsonService,
        ILogger<SimulationFileLoader> logger)
    {
        this.ioService = ioService;
        this.xmlService = xmlService;
        this.jsonService = jsonService;
        this.logger = logger;
    }

    public string SimulationFilePath { get; private set; }

    public SimulationDefinition3 Load(string filePath)
    {
        SimulationFilePath = !string.IsNullOrEmpty(filePath) ? filePath : defaultSimulationFilePath;

        var simDef = LoadDefinitionFromFile(SimulationFilePath);
        if (simDef != null)
        {
            return simDef;
        }
        
        logger.LogWarning("Using sample sim definition");
        return BidibSimulationMapper.Map(SimulationDefinition.Sample);
    }

    public VehicleTrackConfig LoadVehicleTracks(string simulationFilePath)
    {
        var vehicleTracksPath = simulationFilePath
            .Replace(".xml", ".json")
            .Replace(".json", "_vehicle_tracks.json");
        if (!ioService.FileExists(vehicleTracksPath))
        {
            logger.LogDebug("No *_vehicle_tracks.json found alongside simulation file at '{Path}'", vehicleTracksPath);
            return null;
        }

        var config = jsonService.LoadFromFile<VehicleTrackConfig>(vehicleTracksPath);
        if (config == null)
        {
            logger.LogWarning("Failed to load vehicle tracks from '{Path}'", vehicleTracksPath);
            return null;
        }

        logger.LogInformation("Loaded vehicle tracks from '{Path}' ({Count} vehicle(s))", vehicleTracksPath, config.Vehicles?.Length ?? 0);
        return config;
    }

    private SimulationDefinition3 LoadDefinitionFromFile(string simulationFilePath)
    {
        var extension = ioService.GetFileExtension(simulationFilePath);

        switch (extension)
        {
            case ".xml":
            {
                return LoadDefinitionFromXml(simulationFilePath);
            }
            case ".json":
            {
                return LoadDefinitionFromJson(simulationFilePath);
            }
            default:
            {
                logger.LogWarning("Simulation file type '{FileType}' is currently not supported", extension);
                return null;
            }
        }
    }
    
    private SimulationDefinition3 LoadDefinitionFromXml(string simulationFilePath)
    {
        if (xmlService.FileHasNamespace(simulationFilePath, Namespaces.Simulation30NamespaceUrl))
        {
            return LoadDefinitionFromXmlV30(simulationFilePath);
        }

        return LoadDefinitionFromXmlLegacy(simulationFilePath);
    }

    private SimulationDefinition3 LoadDefinitionFromXmlV30(string simulationFilePath)
    {
        var bidibSimulation = xmlService.LoadFromFile<SimulationDefinition3>(simulationFilePath);
        if (bidibSimulation == null)
        {
            logger.LogWarning("Simulation file '{Path}' (v3.0) could not be loaded!", simulationFilePath);
            return null;
        }

        logger.LogInformation("Loaded simulation v3.0 file '{Path}'", simulationFilePath);
        return bidibSimulation;
    }

    private SimulationDefinition3 LoadDefinitionFromXmlLegacy(string simulationFilePath)
    {
        var result = xmlService.ValidateFile(SimulationFilePath, Namespaces.SimulationNamespaceUrl, simulationSchemaFilePath);

        if (result.Result != XmlValidationResult.Valid)
        {
            logger.LogWarning("Simulation file '{SimulationFilePath}' is not valid -> {Result}!", SimulationFilePath, result.Result);
            return null;
        }

        var simDef = xmlService.LoadFromFile<SimulationDefinition>(SimulationFilePath);
        if (simDef == null)
        {
            logger.LogWarning("Simulation file '{SimulationFilePath}' could not be loaded!", simulationFilePath);
            return null;
        }

        var simDef3 = BidibSimulationMapper.Map(simDef);
        if (simDef3 != null)
        {
            return simDef3;
        }

        logger.LogWarning("Simulation file '{SimulationFilePath}' (legacy) could not be mapped!", simulationFilePath);
        return null;
    }
    
    private SimulationDefinition3 LoadDefinitionFromJson(string simulationFilePath)
    {
        var simDef3 = jsonService.LoadFromFile<SimulationDefinition3>(simulationFilePath);
        if(simDef3?.BidibNode != null)
        {
            return simDef3;
        }


        var simDef = jsonService.LoadFromFile<SimulationDefinition>(simulationFilePath);
        
        if (simDef == null)
        {
            logger.LogWarning("Simulation file '{SimulationFilePath}' could not be loaded!", simulationFilePath);
            return null;
        }

        simDef3 = BidibSimulationMapper.Map(simDef);
        if (simDef3 != null)
        {
            return simDef3;
        }

        logger.LogWarning("Simulation file '{SimulationFilePath}' (JSON) could not be mapped!", simulationFilePath);
        return null;
    }
}