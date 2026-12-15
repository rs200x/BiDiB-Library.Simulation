using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace org.bidib.Net.Simulation.Models.Definition;

public class NodeConverter : JsonConverter
{
    public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
    {
        JObject jObject;
        try
        {
            jObject = JObject.Load(reader);
        }
        catch (JsonException)
        {
            return null;
        }
        
        var type = jObject.Value<string>("$type");

        return type switch
        {
            "HubType" => ToType<Hub>(jObject, serializer),
            "MasterType" => ToType<Master>(jObject, serializer),
            _ => ToType<Node>(jObject, serializer)
        };
    }

    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        throw new NotSupportedException("This direction is currently not supported");
    }


    public override bool CanConvert(Type objectType) => true;

    public override bool CanRead => true;
    public override bool CanWrite => false;

    private static T ToType<T>(JToken jObject, JsonSerializer serializer) where T : new()
    {
        var obj = new T();
        serializer.Populate(jObject.CreateReader(), obj);
        return obj;
    }
}