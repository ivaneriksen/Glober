
namespace Glober.Shared;

public static class ContinentExtension
{
    public static string ToDisplayName(this Continent continent) => continent switch
    {
        Continent.NorthAmerica => "North America",
        Continent.SouthAmerica => "South America",
        _ => continent.ToString()
    };
}
