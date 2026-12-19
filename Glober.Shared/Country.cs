
namespace Glober.Shared;

public class Country
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public string? FlagOf { get; set; } 
    public required List<Continent> Continents { get; set; }
    public Subregion? Subregion { get; set; }
    public CountryType Type { get; set; }

}

