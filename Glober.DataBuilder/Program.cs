using Glober.DataBuilder;
using Glober.Shared;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

HttpClient client = new HttpClient();


// COUNTRIES
string countriesUrl = "https://raw.githubusercontent.com/mledoze/countries/master/countries.json";
string jsonSourceCountries = Encoding.UTF8.GetString(await DownloadCachedAsync(client, countriesUrl, "cache/countries.json"));

List<SourceCountry>? sourceCountries = JsonSerializer.Deserialize<List<SourceCountry>>(jsonSourceCountries, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
if (sourceCountries is null)
{
    Console.WriteLine("Error: sourceCountries is null!");
    return 1;
}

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
// MAP
string mapUrl = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_10m_admin_0_map_units.geojson";
string jsonSourceMap = Encoding.UTF8.GetString(await DownloadCachedAsync(client, mapUrl, "cache/map_units.geojson"));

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
// Build and save one shape file per country
string shapesPath = "Glober.App/Data/Shapes";
Directory.CreateDirectory(shapesPath);

foreach (Country c in countries)
{
    // Skip countries Natural Earth has no shape for (like um)
    if (!geoCountries.TryGetValue(c.Id, out List<GeoFeature>? features))
        continue;

    // Turn all of the country's shapes into one set of triangles
    CountryShape shape = MapBuilder.BuildShape(c.Id, features);

    // Save compactly (no indentation), otherwise every number
    // gets its own line and the files become huge
    string shapeJson = JsonSerializer.Serialize(shape);
    File.WriteAllText(Path.Combine(shapesPath, $"{c.Id}.json"), shapeJson);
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


// check which countries are not in geocountries
foreach (Country c in countries)
{
    if (!geoCountries.ContainsKey(c.Id))
        Console.WriteLine($"{c.Id} is not in geoCountries");
}

return 0;
static async Task<byte[]> DownloadCachedAsync(HttpClient client, string url, string cacheFile)
{
    if (File.Exists(cacheFile)) return await File.ReadAllBytesAsync(cacheFile);
    byte[] bytes = await client.GetByteArrayAsync(url);
    Directory.CreateDirectory(Path.GetDirectoryName(cacheFile)!);
    await File.WriteAllBytesAsync(cacheFile, bytes);
    return bytes;
}

static async Task DownloadFlags(string flagSize, string folder, List<Country> countries, HttpClient client)
{

    string flagsUrl = $"https://flagcdn.com/{flagSize}/";
    Directory.CreateDirectory(folder);
    foreach (Country c in countries)
    {
        string flagUrl = $"{flagsUrl}{c.Id}.png";
        string flagPath = Path.Combine(folder, $"{c.Id}.png");
        string cachePath = Path.Combine("cache", "flags", flagSize, $"{c.Id}.png");
        byte[] flagBytes = await DownloadCachedAsync(client, flagUrl, cachePath);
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