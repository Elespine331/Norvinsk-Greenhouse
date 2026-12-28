using SPTarkov.Server.Core.Models.Spt.Mod;

namespace Norvinsk.Harvest;

public sealed record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.elespine233.norvinskgreenhouse";
    public string Name { get; init; } = "NorvinskGreenhouse";
    public string Author { get; init; } = "NorvinskGreenhouse";
    public List<string>? Contributors { get; init; } = [];
    public SemanticVersioning.Version Version { get; init; } = new("0.10.6");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; } = [];
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = [];
    public string? Url { get; init; }
    public string License { get; init; } = "LicenseRef-MITNC-1.0";
}
