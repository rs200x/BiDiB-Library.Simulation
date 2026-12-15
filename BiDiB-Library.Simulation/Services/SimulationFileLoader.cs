using System;
using System.ComponentModel.Composition;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using org.bidib.Net.Core.Models;
using org.bidib.Net.Core.Models.Xml;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.VehicleData;
using org.bidib.Net.Simulation.Models.VehicleTracks;

namespace org.bidib.Net.Simulation.Services;

[Export(typeof(ISimulationFileLoader))]
[PartCreationPolicy(CreationPolicy.Shared)]
public class SimulationFileLoader : ISimulationFileLoader
{
    private const string JsonExtension = ".json";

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
        return SimulationDefinition3.Sample;
    }

    public VehicleTrackConfig LoadVehicleTracks(string simulationFilePath)
    {
        if (string.IsNullOrWhiteSpace(simulationFilePath))
        {
            return null;
        }

        var vehicleTracksPath = simulationFilePath
            .Replace(".xml", JsonExtension, StringComparison.OrdinalIgnoreCase)
            .Replace(JsonExtension, "_vehicle_tracks.json", StringComparison.OrdinalIgnoreCase);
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

    public VehicleDataConfig LoadVehicleData(string simulationFilePath)
    {
        if (string.IsNullOrWhiteSpace(simulationFilePath))
        {
            return null;
        }

        var vehicleDataPath = simulationFilePath
            .Replace(".xml", JsonExtension, StringComparison.OrdinalIgnoreCase)
            .Replace(JsonExtension, "_vehicle_data.json", StringComparison.OrdinalIgnoreCase);

        if (!ioService.FileExists(vehicleDataPath))
        {
            logger.LogDebug("No *_vehicle_data.json found alongside simulation file at '{Path}'", vehicleDataPath);
            return null;
        }

        var config = jsonService.LoadFromFile<VehicleDataConfig>(vehicleDataPath);
        if (config == null)
        {
            logger.LogWarning("Failed to load vehicle data from '{Path}'", vehicleDataPath);
            return null;
        }

        logger.LogInformation("Loaded vehicle data from '{Path}' ({Count} vehicle(s))", vehicleDataPath, config.Vehicles?.Length ?? 0);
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
            case JsonExtension:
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
        SimulationDefinition3 bidibSimulation;
        if (ioService.FileExists(simulationFilePath))
        {
            try
            {
                bidibSimulation = SimulationXmlSerializer.Deserialize(simulationFilePath);
            }
            catch (Exception ex) when (ex is InvalidOperationException or XmlException or IOException)
            {
                logger.LogWarning(ex, "Simulation file '{Path}' (v3.0) could not be loaded!", simulationFilePath);
                return null;
            }
        }
        else
        {
            bidibSimulation = xmlService.LoadFromFile<SimulationDefinition3>(simulationFilePath);
        }

        if (bidibSimulation == null)
        {
            logger.LogWarning("Simulation file '{Path}' (v3.0) could not be loaded!", simulationFilePath);
            return null;
        }

        PopulatePortSignalQualitiesFromXml(bidibSimulation, simulationFilePath);

        logger.LogInformation("Loaded simulation v3.0 file '{Path}'", simulationFilePath);
        return bidibSimulation;
    }

    private SimulationDefinition3 LoadDefinitionFromXmlLegacy(string simulationFilePath)
    {
        var result = xmlService.ValidateFile(simulationFilePath, Namespaces.SimulationNamespaceUrl, simulationSchemaFilePath);

        if (result.Result != XmlValidationResult.Valid)
        {
            logger.LogWarning("Simulation file '{SimulationFilePath}' is not valid -> {Result}!", simulationFilePath, result.Result);
            return null;
        }

        var simDef = xmlService.LoadFromFile<SimulationDefinition>(simulationFilePath);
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
        if (simDef3?.BidibNode != null)
        {
            PopulatePortSignalQualitiesFromJson(simDef3, simulationFilePath);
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

    private void PopulatePortSignalQualitiesFromXml(SimulationDefinition3 definition, string simulationFilePath)
    {
        if (definition?.BidibNode == null)
        {
            return;
        }

        var content = ioService.GetData(simulationFilePath);
        if (string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        try
        {
            var doc = XDocument.Parse(content);
            var rootNodeElement = doc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "bidibNode");
            if (rootNodeElement != null)
            {
                ExtractPortSignalQualitiesFromXmlNode(rootNodeElement, definition.BidibNode);
            }
        }
        catch (XmlException ex)
        {
            logger.LogDebug(ex, "Could not parse optional feedbackPort signalQuality attributes from XML '{Path}'", simulationFilePath);
        }
    }

    private static void ExtractPortSignalQualitiesFromXmlNode(XElement nodeElement, BidibSimulationNode simNode)
    {
        var feedbackPortsElement = nodeElement.Elements().FirstOrDefault(e => e.Name.LocalName == "feedbackPorts");
        if (feedbackPortsElement != null)
        {
            foreach (var portElement in feedbackPortsElement.Elements().Where(e => e.Name.LocalName == "feedbackPort"))
            {
                var numberAttr = portElement.Attribute("number")?.Value;
                var qualityAttr = portElement.Attribute("signalQuality")?.Value;
                if (int.TryParse(numberAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var portNumber)
                    && int.TryParse(qualityAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quality))
                {
                    simNode.FeedbackPortSignalQualities[portNumber] = quality;
                }
            }
        }

        if (simNode.SubNodes is not { Length: > 0 })
        {
            return;
        }

        var subNodesElement = nodeElement.Elements().FirstOrDefault(e => e.Name.LocalName == "subNodes");
        if (subNodesElement == null)
        {
            return;
        }

        var childElements = subNodesElement.Elements().Where(e => e.Name.LocalName == "bidibNode").ToArray();
        var count = Math.Min(childElements.Length, simNode.SubNodes.Length);
        for (var i = 0; i < count; i++)
        {
            ExtractPortSignalQualitiesFromXmlNode(childElements[i], simNode.SubNodes[i]);
        }
    }

    private void PopulatePortSignalQualitiesFromJson(SimulationDefinition3 definition, string simulationFilePath)
    {
        if (definition?.BidibNode == null)
        {
            return;
        }

        var content = ioService.GetData(simulationFilePath);
        if (string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        try
        {
            var root = JObject.Parse(content);
            var rootNodeToken = root.GetValue("bidibNode", StringComparison.OrdinalIgnoreCase) as JObject;
            if (rootNodeToken != null)
            {
                ExtractPortSignalQualitiesFromJsonNode(rootNodeToken, definition.BidibNode);
            }
        }
        catch (JsonException ex)
        {
            logger.LogDebug(ex, "Could not parse optional feedbackPort signalQuality properties from JSON '{Path}'", simulationFilePath);
        }
    }

    private static void ExtractPortSignalQualitiesFromJsonNode(JObject nodeObject, BidibSimulationNode simNode)
    {
        ExtractFeedbackPortSignalQualitiesFromJson(nodeObject, simNode);

        if (simNode.SubNodes is not { Length: > 0 })
        {
            return;
        }

        if (nodeObject.GetValue("subNodes", StringComparison.OrdinalIgnoreCase) is not JArray subNodes)
        {
            return;
        }

        var count = Math.Min(subNodes.Count, simNode.SubNodes.Length);
        for (var i = 0; i < count; i++)
        {
            if (subNodes[i] is JObject childObject)
            {
                ExtractPortSignalQualitiesFromJsonNode(childObject, simNode.SubNodes[i]);
            }
        }
    }

    private static void ExtractFeedbackPortSignalQualitiesFromJson(JObject nodeObject, BidibSimulationNode simNode)
    {
        if (nodeObject.GetValue("feedbackPorts", StringComparison.OrdinalIgnoreCase) is not JArray feedbackPorts)
        {
            return;
        }

        foreach (var portObject in feedbackPorts.OfType<JObject>())
        {
            var numberToken = portObject.GetValue("number", StringComparison.OrdinalIgnoreCase);
            var qualityToken = portObject.GetValue("signalQuality", StringComparison.OrdinalIgnoreCase);
            if (numberToken?.Type == JTokenType.Integer && qualityToken?.Type == JTokenType.Integer)
            {
                simNode.FeedbackPortSignalQualities[numberToken.Value<int>()] = qualityToken.Value<int>();
            }
        }
    }
}