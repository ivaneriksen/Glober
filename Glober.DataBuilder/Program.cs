using Glober.DataBuilder;
using Glober.Shared;
using System.Text.Json;
using System.Text.Json.Serialization;


HttpClient client = new HttpClient();

string countriesUrl = "https://raw.githubusercontent.com/mledoze/countries/master/countries.json";
string jsonSourceCountries = await client.GetStringAsync(countriesUrl);

List<SourceCountry>? sourceCountries = JsonSerializer.Deserialize<List<SourceCountry>>(jsonSourceCountries, new JsonSerializerOptions { PropertyNameCaseInsensitive= true });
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
        Type = GetCountryType(sourceCountry)
    });
}
string path = "Glober.App/Data/Countries";
Directory.CreateDirectory(path);
JsonSerializerOptions writeOptions = new JsonSerializerOptions 
{
    WriteIndented = true,
    Converters = { new JsonStringEnumConverter() }
};
foreach (Country c in countries)
{
    string combinedPath = Path.Combine(path, $"{c.Id}.json");
    string countryJson = JsonSerializer.Serialize(c, writeOptions);
    File.WriteAllText(combinedPath, countryJson);
}

await DownloadFlags("h40", "Glober.App/Data/Flags/Small", countries, client);
await DownloadFlags("h240", "Glober.App/Data/Flags/Large", countries, client);

foreach (Country c in countries)
{
    Console.WriteLine($"{c.Id}, {c.Name}, {c.Type}");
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
static CountryType GetCountryType(SourceCountry sourceCountry)
{
    if (sourceCountry.Cca2 == "PS" || sourceCountry.Cca2 == "VA") return CountryType.Observer;
    else if (sourceCountry.UnMember) return CountryType.UNMember;
    else return CountryType.Territory;
}