using Glober.DataBuilder;
using Glober.Shared;
using System.Security.Cryptography;
using System.Text.Json;

HttpClient client = new HttpClient();


// COUNTRIES
string countriesUrl = "https://raw.githubusercontent.com/mledoze/countries/master/countries.json";
string jsonSourceCountries = await client.GetStringAsync(countriesUrl);

List<SourceCountry>? sourceCountries = JsonSerializer.Deserialize<List<SourceCountry>>(jsonSourceCountries, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
if (sourceCountries is null)
{
    Console.WriteLine("Error: sourceCountries is null!");
    return 1;
}
/*
// print all subregions to console
HashSet<string> subregions = new();
foreach (SourceCountry sc in sourceCountries)
{
    if (!string.IsNullOrEmpty(sc.Subregion))
        subregions.Add(sc.Subregion);
}
foreach (string s in subregions.Order()) Console.WriteLine(s);
*/
List<Country> countries = new List<Country>();
foreach (SourceCountry sourceCountry in sourceCountries)
{
    countries.Add(new Country
    {
        Id = sourceCountry.Cca2.ToLower(),
        Name = sourceCountry.Name.Common,
        Type = GetCountryType(sourceCountry),
        Continents = [GetContinent(sourceCountry)],
        Subregion = GetSubregion(sourceCountry)
    });
}


await DownloadFlags("h40", "Glober.App/Data/Flags/Small", countries, client);
await DownloadFlags("h240", "Glober.App/Data/Flags/Large", countries, client);

// Check for duplicate flags
Dictionary<string, string> ownerIdByFlagHash = new Dictionary<string, string>();
foreach (Country c in countries.OrderBy(country => country.Type))
{
    string flagPath = Path.Combine("Glober.App/Data/Flags/Large", $"{c.Id}.png");
    string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(flagPath)));
    if (ownerIdByFlagHash.TryGetValue(hash, out string? ownerId))
    {
        c.FlagOf = ownerId;
    }
    else
    {
        ownerIdByFlagHash[hash] = c.Id;
    }
}
// Manual overrides: flags that are officially identical but whose files differ
Dictionary<string, string> flagOfOverrides = new()
{
    { "hm", "au" } // Heard Island uses Australia's flag, but flagcdn has a different blue
};
foreach (var (id, ownerId) in flagOfOverrides)
{
    Country country = countries.First(c => c.Id == id);
    country.FlagOf = ownerId;
}
// Manual overrides: Countries that are part of more than one continent. Main continent at index 0
Dictionary<string, List<Continent>> continentOverrides = new()
{
    { "ru", [Continent.Europe, Continent.Asia] },
    { "tr", [Continent.Europe, Continent.Asia] },
    { "kz", [Continent.Asia, Continent.Europe] },
    { "az", [Continent.Asia, Continent.Europe] },
    { "ge", [Continent.Asia, Continent.Europe] },
    { "eg", [Continent.Africa, Continent.Asia] }
};
foreach (var (id, continents) in continentOverrides)
{
    Country country = countries.First(c => c.Id == id);
    country.Continents = continents;
}

// Save countries to JSON files
string path = "Glober.App/Data/Countries";
Directory.CreateDirectory(path);

foreach (Country c in countries)
{
    string combinedPath = Path.Combine(path, $"{c.Id}.json");
    string countryJson = JsonSerializer.Serialize(c, JsonSettings.Options);
    File.WriteAllText(combinedPath, countryJson);
}
/*
// print colonies that have flags of their owner
foreach (Country c in countries)
{
    if (c.FlagOf is not null)
        Console.WriteLine($"{c.Id}, {c.Name}, {c.Type}, {c.Continents[0].ToDisplayName()} -> {c.FlagOf}");
}
*/

// MAP
string mapUrl = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_10m_admin_0_map_units.geojson";
string jsonSourceMap = await client.GetStringAsync(mapUrl);

GeoFeatureCollection? sourceMap = JsonSerializer.Deserialize<GeoFeatureCollection>(jsonSourceMap, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
if (sourceMap is null)
{
    Console.WriteLine("Error: sourceMap is null!");
    return 1;
}
Console.WriteLine(sourceMap.Features.Count);
Dictionary<string, List<GeoFeature>> geoCountries = new();
foreach (GeoFeature gf in sourceMap.Features)
{
    string key = gf.Properties.IsoA2Eh.ToLower();
    if (key != "-99")
    {
        if (!geoCountries.TryGetValue(key, out List<GeoFeature>? shapes))
        {
            shapes = new List<GeoFeature>();
            geoCountries[key] = shapes;
        }
        shapes.Add(gf);
    }
}
// check which countries are not in geocountries
foreach (Country c in countries)
{
    if (!geoCountries.ContainsKey(c.Id))
        Console.WriteLine($"{c.Id} is not in geoCountries");
}
    
return 0;

static async Task DownloadFlags(string flagSize, string folder, List<Country> countries, HttpClient client)
{

    string flagsUrl = $"https://flagcdn.com/{flagSize}/";
    Directory.CreateDirectory(folder);
    foreach (Country c in countries)
    {
        string flagUrl = $"{flagsUrl}{c.Id}.png";
        string flagPath = Path.Combine(folder, $"{c.Id}.png");
        byte[] flagBytes = await client.GetByteArrayAsync(flagUrl);
        await File.WriteAllBytesAsync(flagPath, flagBytes);
    }
}
static Subregion? GetSubregion(SourceCountry s)
{
    if (string.IsNullOrEmpty(s.Subregion)) return null;
    return Enum.Parse<Subregion>(s.Subregion.Replace(" ", "").Replace("-", ""), ignoreCase: true);
}
static Continent GetContinent(SourceCountry s) => (s.Region, s.Subregion) switch
{
    ("Africa", _) => Continent.Africa,
    ("Antarctic", _) => Continent.Antarctic,
    ("Asia", _) => Continent.Asia,
    ("Europe", _) => Continent.Europe,
    ("Oceania", _) => Continent.Oceania,
    ("Americas", "South America") => Continent.SouthAmerica,
    ("Americas", _) => Continent.NorthAmerica,
    _ => throw new InvalidDataException($"Unknown region for {s.Name.Common}: {s.Region}")
};
static CountryType GetCountryType(SourceCountry sourceCountry)
{
    if (sourceCountry.Cca2 == "PS" || sourceCountry.Cca2 == "VA") return CountryType.Observer;
    else if (sourceCountry.UnMember) return CountryType.UNMember;
    else return CountryType.Territory;
}