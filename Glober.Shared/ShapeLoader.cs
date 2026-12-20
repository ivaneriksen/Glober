
using System.Text.Json;

namespace Glober.Shared;

public static class ShapeLoader
{
    public static Dictionary<string, CountryShape> LoadAll(string folder)
    {
        Dictionary<string, CountryShape> shapes = new Dictionary<string, CountryShape>();
        foreach (string file in Directory.GetFiles(folder, "*.json"))
        {
            CountryShape? shape = JsonSerializer.Deserialize<CountryShape>(File.ReadAllText(file), JsonSettings.Options);
            if (shape is null)
            {
                throw new InvalidDataException($"Error: countryshape is null for file {file}");
            }
            shapes.Add(shape.Id, shape);
        }
        return shapes;
    }
}
