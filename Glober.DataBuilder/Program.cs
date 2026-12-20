﻿using Glober.DataBuilder;
using Glober.Shared;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// =====================================================================
// Glober.DataBuilder
// Development-time tool (not shipped with the game). Downloads raw data,
// cleans it up and writes the files loaded by Glober.App:
//   Glober.App/Data/Countries/<id>.json   one Country per file
//   Glober.App/Data/Flags/Large|Small/<id>.png
//   Glober.App/Data/Shapes/<id>.json      triangulated map shapes
//
// Section order matters:
//   1. Countries  2. Manual corrections  3. Flags  4. Map  5. Save
// Any change to a Country must happen before section 5, otherwise it is
// not included in the JSON output.
//
// All downloads go through DownloadCachedAsync. Subsequent runs read from
// the cache folder instead of the network; delete the folder to refresh.
// =====================================================================

HttpClient client = new HttpClient();

// Source files use lowercase property names, so they are read
// case-insensitively. A single shared instance lets the serializer
// reuse its internal metadata cache.
JsonSerializerOptions sourceOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };


// ---------------------------------------------------------------------
// 1. COUNTRIES
// Downloads mledoze/countries and converts each SourceCountry (source
// format) into a Country (Glober.Shared format).
// ---------------------------------------------------------------------
string countriesUrl = "https://raw.githubusercontent.com/mledoze/countries/master/countries.json";
string jsonSourceCountries = Encoding.UTF8.GetString(await DownloadCachedAsync(client, countriesUrl, "cache/countries.json"));

List<SourceCountry>? sourceCountries = JsonSerializer.Deserialize<List<SourceCountry>>(jsonSourceCountries, sourceOptions);
if (sourceCountries is null)
{
    Console.WriteLine("Error: could not parse countries.json");
    return 1;
}

List<Country> countries = new List<Country>();
foreach (SourceCountry sourceCountry in sourceCountries)
{
    countries.Add(new Country
    {
        Id = sourceCountry.Cca2.ToLower(),               // Ids are lowercase ISO codes, e.g. "dk"
        Name = sourceCountry.Name.Common,
        Type = GetCountryType(sourceCountry),
        Continents = [GetContinent(sourceCountry)],      // single continent; see overrides in section 2
        Subregion = GetSubregion(sourceCountry)
    });
}


// ---------------------------------------------------------------------
// 2. MANUAL CORRECTIONS
// Fixes for errors and gaps in the source data. Kept in code rather than
// in the JSON output, since the output is regenerated on every run.
// ---------------------------------------------------------------------

// Transcontinental countries. Main continent first, so Continents[0]
// can be used where only one continent is displayed.
Dictionary<string, List<Continent>> continentOverrides = new()
{
    { "ru", [Continent.Europe, Continent.Asia] },
    { "tr", [Continent.Europe, Continent.Asia] },
    { "kz", [Continent.Asia, Continent.Europe] },
    { "az", [Continent.Asia, Continent.Europe] },
    { "ge", [Continent.Asia, Continent.Europe] },
    { "eg", [Continent.Africa, Continent.Asia] }
};
// Deconstruction: each entry is split into its key (id) and value (continents)
foreach (var (id, continents) in continentOverrides)
{
    Country country = countries.First(c => c.Id == id);
    country.Continents = continents;
}


// ---------------------------------------------------------------------
// 3. FLAGS
// Downloads both flag sizes, then marks territories that use another
// country's flag (e.g. Svalbard uses Norway's). The flag quiz skips
// these, since such questions would have no unique answer.
// ---------------------------------------------------------------------
await DownloadFlags("h40", "Glober.App/Data/Flags/Small", countries, client);
await DownloadFlags("h240", "Glober.App/Data/Flags/Large", countries, client);

// Duplicate detection via SHA256: identical files produce identical
// hashes. Countries are ordered by Type (UNMember is the first enum
// value), so UN members always become the owner of a shared flag.
Dictionary<string, string> ownerIdByFlagHash = new Dictionary<string, string>();
foreach (Country c in countries.OrderBy(country => country.Type))
{
    string flagPath = Path.Combine("Glober.App/Data/Flags/Large", $"{c.Id}.png");
    string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(flagPath)));
    if (ownerIdByFlagHash.TryGetValue(hash, out string? ownerId))
    {
        c.FlagOf = ownerId;               // flag already seen: mark as borrowed
    }
    else
    {
        ownerIdByFlagHash[hash] = c.Id;   // first occurrence: this country owns the flag
    }
}

// Officially identical flags whose image files differ slightly,
// so the hash comparison above does not detect them.
Dictionary<string, string> flagOfOverrides = new()
{
    { "hm", "au" } // Heard Island uses Australia's flag; flagcdn's file uses a different blue
};
foreach (var (id, ownerId) in flagOfOverrides)
{
    Country country = countries.First(c => c.Id == id);
    country.FlagOf = ownerId;
}


// ---------------------------------------------------------------------
// 4. MAP
// Downloads Natural Earth country borders and converts each country into
// triangles for rendering. The "map units" dataset is used instead of
// "countries" because it separates overseas regions such as French Guiana.
// ---------------------------------------------------------------------
string mapUrl = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_10m_admin_0_map_units.geojson";
string jsonSourceMap = Encoding.UTF8.GetString(await DownloadCachedAsync(client, mapUrl, "cache/map_units.geojson"));

GeoFeatureCollection? sourceMap = JsonSerializer.Deserialize<GeoFeatureCollection>(jsonSourceMap, sourceOptions);
if (sourceMap is null)
{
    Console.WriteLine("Error: could not parse map_units.geojson");
    return 1;
}
Console.WriteLine($"Map features: {sourceMap.Features.Count}");

// Groups features by country code. A country can consist of several
// features (e.g. the four parts of the UK, or Kazakhstan + Baikonur),
// so each code maps to a list. "-99" marks areas without an ISO code
// (e.g. Northern Cyprus) and is skipped.
Dictionary<string, List<GeoFeature>> geoCountries = new();
foreach (GeoFeature gf in sourceMap.Features)
{
    string key = gf.Properties.IsoA2Eh.ToLower();
    if (key == "-99")
        continue;

    // Creates the list on first occurrence of the code. featureList refers
    // to the same list object stored in the dictionary, so Add() updates
    // the dictionary entry directly.
    if (!geoCountries.TryGetValue(key, out List<GeoFeature>? featureList))
    {
        featureList = new List<GeoFeature>();
        geoCountries[key] = featureList;
    }
    featureList.Add(gf);
}

// Reports countries without a shape. Currently only "um" (US Minor
// Outlying Islands), which is accepted; map modes skip such countries.
foreach (Country c in countries)
{
    if (!geoCountries.ContainsKey(c.Id))
        Console.WriteLine($"No map shape: {c.Id} ({c.Name})");
}

// Builds and saves one shape file per country
string shapesPath = "Glober.App/Data/Shapes";
Directory.CreateDirectory(shapesPath);

foreach (Country c in countries)
{
    // Countries without a shape are skipped ("continue" moves to the next iteration)
    if (!geoCountries.TryGetValue(c.Id, out List<GeoFeature>? features))
        continue;

    // Combines all of the country's features into a single triangle mesh
    CountryShape shape = MapBuilder.BuildShape(c.Id, features);

    // Serialized without indentation: indented output would place every
    // number on its own line and inflate the file size considerably.
    string shapeJson = JsonSerializer.Serialize(shape);
    File.WriteAllText(Path.Combine(shapesPath, $"{c.Id}.json"), shapeJson);
}


// ---------------------------------------------------------------------
// 5. SAVE COUNTRIES
// Runs last, so all changes made above (continents, FlagOf, ...) are
// included. JsonSettings.Options is shared with Glober.App, which keeps
// writing and reading consistent (enums as strings, nulls omitted).
// ---------------------------------------------------------------------
string countriesPath = "Glober.App/Data/Countries";
Directory.CreateDirectory(countriesPath);

foreach (Country c in countries)
{
    string countryPath = Path.Combine(countriesPath, $"{c.Id}.json");
    string countryJson = JsonSerializer.Serialize(c, JsonSettings.Options);
    File.WriteAllText(countryPath, countryJson);
}

Console.WriteLine($"Done: {countries.Count} countries written.");

// Exit code: 0 = success, 1 = error (see the null checks above)
return 0;


// =====================================================================
// HELPER METHODS
// Local function definitions. They are executed only when called from
// the code above, not in the order they appear here.
// =====================================================================

// Returns the file's bytes from the cache if present; otherwise downloads
// the file and stores it in the cache.
// async Task<byte[]>: returns a task that completes with the bytes;
// callers use await to obtain the byte[] itself.
static async Task<byte[]> DownloadCachedAsync(HttpClient client, string url, string cacheFile)
{
    if (File.Exists(cacheFile))
        return await File.ReadAllBytesAsync(cacheFile);

    byte[] bytes = await client.GetByteArrayAsync(url);
    Directory.CreateDirectory(Path.GetDirectoryName(cacheFile)!); // target folder must exist before writing
    await File.WriteAllBytesAsync(cacheFile, bytes);
    return bytes;
}

// Downloads one flag size (e.g. "h240") for all countries. Each file is
// stored twice: in the cache, and in the Glober.App data folder used at runtime.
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

// Maps the source subregion text to the Subregion enum, e.g.
// "South-Eastern Asia" -> "SouthEasternAsia" -> Subregion.SouthEasternAsia.
// ignoreCase covers "Australia and New Zealand" -> "AustraliaandNewZealand".
// Returns null for Antarctica, which has no subregion.
static Subregion? GetSubregion(SourceCountry s)
{
    if (string.IsNullOrEmpty(s.Subregion)) return null;
    return Enum.Parse<Subregion>(s.Subregion.Replace(" ", "").Replace("-", ""), ignoreCase: true);
}

// Tuple switch on region and subregion; "_" matches any value.
// Cases are evaluated top to bottom, so the South America case must
// precede the general Americas case.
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

// Observers are checked first: the source data incorrectly marks
// Vatican as a UN member, so the hardcoded list takes precedence.
static CountryType GetCountryType(SourceCountry sourceCountry)
{
    if (sourceCountry.Cca2 == "PS" || sourceCountry.Cca2 == "VA") return CountryType.Observer;
    else if (sourceCountry.UnMember) return CountryType.UNMember;
    else return CountryType.Territory;
}
