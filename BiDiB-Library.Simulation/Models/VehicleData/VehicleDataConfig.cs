using Newtonsoft.Json;

namespace org.bidib.Net.Simulation.Models.VehicleData;

public class VehicleDataConfig
{
    [JsonProperty("vehicles")]
    public VehicleDataDefinition[] Vehicles { get; set; } = [];
}

public class VehicleDataDefinition
{
    [JsonProperty("address")]
    public ushort Address { get; set; }

    [JsonProperty("signalQuality")]
    public int? SignalQuality { get; set; }

    [JsonProperty("feedbackPorts")]
    public VehicleFeedbackPortData[] FeedbackPorts { get; set; } = [];

    [JsonProperty("configurationVariables")]
    public VehicleCvData[] ConfigurationVariables { get; set; } = [];
}

public class VehicleFeedbackPortData
{
    [JsonProperty("nodeAddress")]
    public string NodeAddress { get; set; }

    [JsonProperty("portNumber")]
    public int PortNumber { get; set; }

    [JsonProperty("signalQuality")]
    public int? SignalQuality { get; set; }
}

public class VehicleCvData
{
    [JsonProperty("number")]
    public int Number { get; set; }

    [JsonProperty("value")]
    public byte Value { get; set; }
}
