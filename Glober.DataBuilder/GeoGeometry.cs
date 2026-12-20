
using System.Text.Json;

namespace Glober.DataBuilder;

internal class GeoGeometry
{
    public required string Type { get; set; }
    public JsonElement Coordinates { get; set; }
}
