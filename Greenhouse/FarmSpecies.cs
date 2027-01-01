using System.Globalization;

// Linked into client, server and offline baker. Species and plot numbers are
// persistent keys. The seed packet range 09x belongs to hydroponic solution.
internal static class FarmSpecies
{
    internal const int Count = 13, Slots = 6;
    private enum Rack { Soil, Low, Trellis }
    private static readonly Rack[] Layout = [Rack.Soil, Rack.Soil, Rack.Soil, Rack.Soil, Rack.Low, Rack.Trellis];
    private readonly record struct Variety(string Code, Rack Rack, int Batches, int Seeds, int Bench, int Art);
    private static readonly Variety[] Crops =
    [
        new("tomato",     Rack.Soil,    3, 5, 411,   0),
        new("beet",       Rack.Soil,    1, 6, 403,  10),
        new("cabbage",    Rack.Soil,    1, 6, 404,  20),
        new("potato",     Rack.Soil,    1, 3, 405,  30),
        new("carrot",     Rack.Soil,    1, 6, 406,  40),
        new("onion",      Rack.Soil,    1, 3, 407,  50),
        new("dill",       Rack.Soil,    1, 6, 408,  60),
        new("lettuce",    Rack.Low,     1, 6, 409,  70),
        new("cucumber",   Rack.Trellis, 2, 5, 412,  80),
        new("garlic",     Rack.Soil,    1, 6, 413, 200),
        new("radish",     Rack.Soil,    1, 6, 414, 210),
        new("pepper",     Rack.Soil,    3, 5, 415, 220),
        new("strawberry", Rack.Low,     3, 4, 416, 230)
    ];

    internal static bool Supports(int crop, int slot) =>
        (uint)crop < Count && (uint)slot < Slots && Crops[crop].Rack == Layout[slot];
    internal static bool Hydro(int slot) => Layout[slot] != Rack.Soil;
    internal static string Code(int crop) => Crops[crop].Code;
    internal static int Batches(int crop) => Crops[crop].Batches;
    internal static bool Repeats(int crop) => Batches(crop) > 1;
    internal static int SeedCount(int crop) => Crops[crop].Seeds;
    internal static int BenchNumber(int crop) => Crops[crop].Bench;
    internal static string BenchId(int crop) => "676900000000000000000" + BenchNumber(crop).ToString("D3", CultureInfo.InvariantCulture);
    internal static int ArtKey(int crop, int grade) => Crops[crop].Art + grade;
    internal static string ItemId(int crop, int grade)
    {
        if (grade is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(grade));
        return crop == 0 ? "67670000000000000000007" + grade.ToString(CultureInfo.InvariantCulture)
            : "676800000000000000000" + ArtKey(crop, grade).ToString("D3", CultureInfo.InvariantCulture);
    }
    internal static string PlantId(int slot, int crop, int batch, bool gold = false)
    {
        if (!Supports(crop, slot) || batch < 1 || batch > Batches(crop) || (gold && Hydro(slot)))
            throw new ArgumentOutOfRangeException(nameof(crop), "Unsupported greenhouse order");
        if (!gold && slot == 0 && crop == 0) return "67670000000000000000008" + batch.ToString(CultureInfo.InvariantCulture);
        return (gold ? "67670000000000000009" : "67670000000000000008")
            + FormattableString.Invariant($"{slot}{crop:D2}{batch}");
    }
}
