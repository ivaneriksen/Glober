
using System.Text.Json.Serialization;

namespace Glober.DataBuilder;

internal class GeoProperties
{
    [JsonPropertyName("ISO_A2_EH")]
    public required string IsoA2Eh { get; set; }
    [JsonPropertyName("NAME")]
    public string? Name { get; set; }
}
