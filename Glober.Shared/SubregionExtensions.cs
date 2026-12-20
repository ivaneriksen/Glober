
namespace Glober.Shared;

public static class SubregionExtensions
{
    public static string ToDisplayName(this Subregion subregion) => subregion switch
    {
        Subregion.AustraliaAndNewZealand => "Australia and New Zealand",
        Subregion.CentralAmerica => "Central America",
        Subregion.CentralAsia => "Central Asia",
        Subregion.CentralEurope => "Central Europe",
        Subregion.EasternAfrica => "Eastern Africa",
        Subregion.EasternAsia => "Eastern Asia",
        Subregion.EasternEurope => "Eastern Europe",
        Subregion.MiddleAfrica => "Middle Africa",
        Subregion.NorthAmerica => "North America",
        Subregion.NorthernAfrica => "Northern Africa",
        Subregion.NorthernEurope => "Northern Europe",
        Subregion.SouthAmerica => "South America",
        Subregion.SouthEasternAsia => "Southeast Asia",
        Subregion.SoutheastEurope => "Southeast Europe",
        Subregion.SouthernAfrica => "Southern Africa",
        Subregion.SouthernAsia => "Southern Asia",
        Subregion.SouthernEurope => "Southern Europe",
        Subregion.WesternAfrica => "Western Africa",
        Subregion.WesternAsia => "Western Asia",
        Subregion.WesternEurope => "Western Europe",
        _ => subregion.ToString()
    };
}
