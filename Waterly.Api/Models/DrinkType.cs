namespace Waterly.Api.Models;

// What the user drank. Old clients do not send it, so Water is the default.
// Stored as a string, so new values can be added at the end without a data migration.
public enum DrinkType
{
    Water,
    SparklingWater,
    HerbalTea,
    Tea,
    Coffee,
    Milk,
    Ayran,
    Juice,
    Soda,
    SportsDrink
}

// How much of a drink counts as water. These are rounded values in the spirit of the
// Beverage Hydration Index: a little lower for caffeine and sugar, never zero.
public static class DrinkCatalog
{
    public static double HydrationFactor(DrinkType type) => type switch
    {
        DrinkType.Water or DrinkType.SparklingWater or DrinkType.HerbalTea or DrinkType.SportsDrink => 1.0,
        DrinkType.Tea or DrinkType.Milk or DrinkType.Ayran => 0.9,
        DrinkType.Juice => 0.85,
        DrinkType.Coffee or DrinkType.Soda => 0.8,
        _ => 1.0
    };

    // The amount that is added to the daily goal for a drink of the given volume.
    public static int HydrationMl(DrinkType type, int volumeMl) =>
        Math.Max(1, (int)Math.Round(volumeMl * HydrationFactor(type), MidpointRounding.AwayFromZero));
}
