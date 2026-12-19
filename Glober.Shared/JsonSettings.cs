
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Glober.Shared;

public static class JsonSettings
{
    public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}
