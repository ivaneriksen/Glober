
namespace Glober.DataBuilder;

internal class SourceCountry
{
    public required string Cca2 { get; set; }
    public bool UnMember { get; set; }
    public required SourceName Name { get; set; }
    public required string Region { get; set; }
    public string? Subregion { get; set; }
}

