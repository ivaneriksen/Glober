
using System.Text.Json;

namespace Glober.Shared;

public static class CountryLoader
{
    public static List<Country> LoadAll(string folder)
    {
        List<Country> countries = new List<Country>();
        foreach (string file in Directory.GetFiles(folder, "*.json"))
        {
            Country? country = JsonSerializer.Deserialize<Country>(File.ReadAllText(file), JsonSettings.Options);
            if (country is null)
            {
                throw new InvalidDataException($"Error: country is null for file {file}");
            }
            countries.Add(country);
        }
        return countries;
    }
}
