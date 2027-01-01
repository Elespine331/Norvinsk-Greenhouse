"""Extract pure catalog, menu and order logic into a standalone .NET 10 check.
Usage: python isolate.py <isolated-output-dir>. Then build and run Contracts.csproj there.
No server dependencies, game processes, profile files or network requests.
"""
from pathlib import Path
import sys,shutil

here=Path(__file__).resolve().parent
root=here.parents[1]
s=root/'Greenhouse-Server'
g=root/'Greenhouse'
out=Path(sys.argv[1]).absolute()
out.mkdir(parents=True,exist_ok=True)
def snippet(src, start, end=None):
    v=src.read_text(encoding='utf-8-sig')
    a=v.index(start)
    return v[a:v.index(end,a) if end else None]
def write(name,text): (out/name).write_text(text,encoding='utf8')
# Bake just the spoon geometry using Numerics in place of Unity's vector types.
# The optional files are for CPU review only. No managed or native game code runs.
write('Bites.cs', '''using System.Numerics;
using static System.MathF;
static class Bites {
    internal static void Export(int item, string dir) {
''' + snippet(g/'MealBite.cs','        int k=', '        var mesh=new Mesh') + '''
        using var w=new BinaryWriter(File.Create(Path.Combine(dir,item+".bin")));
        w.Write(v.Count);w.Write(f.Count);
        for(int i=0;i<v.Count;i++){
            w.Write(v[i].X);w.Write(v[i].Y);w.Write(v[i].Z);w.Write(uv[i].X);w.Write(uv[i].Y);
        }
        foreach(var index in f)w.Write(index);
    }
}
''')
for path in (here/'Cases.cs',here/'Types.cs',g/'FarmSpecies.cs'):
    shutil.copyfile(path,out/path.name)
write('SlotState.cs',snippet(g/'SlotState.cs','internal sealed partial class Room'))
write('Contracts.csproj','''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><Nullable>annotations</Nullable>
<NuGetAudit>false</NuGetAudit><RestoreSources>$(MSBuildProjectDirectory)</RestoreSources>
</PropertyGroup>
</Project>''')
q=s/'Produce.cs'
b=s/'Bed.cs'
k=s/'KitchenGuard.cs'
c=g/'TomatoClient.cs'
o=g/'OverviewView.cs'
p=g/'PropagationClient.cs'
write('Extracted.cs','\n'.join([
 'using System.Text.Json; using System.Globalization;',
 snippet(q,'public static class Produce','// Register before'),
 'public sealed partial class ProduceRegistration {',
 snippet(q,'    private const string TeaPacket','    public Task'),
 snippet(q,'    private static LocaleDetails','    private void Register'),'}',
 snippet(s/'ProduceCatalog.cs','public sealed partial class'),
 snippet(s/'HarvestTexts.cs','public sealed partial class'),
 snippet(s/'KitchenCatalog.cs','internal static class KitchenCatalog','    private void RegisterDishes'),'}',
 snippet(s/'KitchenRecipes.cs','internal sealed record KitchenPlan','[Injectable'),
 snippet(s/'Beds.cs','internal sealed record Planting'),
 snippet(b,'internal static partial class TomatoBed','    internal static readonly object Gate'),
 snippet(b,'    internal static string? CheckInputs','[Injectable'),
 snippet(s/'StashCounts.cs','internal static class StashCounts'),
 snippet(s/'Propagation.cs','internal static class Propagation'),
 snippet(k,'internal static class KitchenGuard','    // The stock'),
 snippet(k,'    internal static bool Ready','[Injectable' if '[Injectable' in k.read_text('utf8').split('    internal static bool Ready')[1] else 'internal sealed class KitchenStartPatch'),
 'internal static class Homestead { internal static int Level(PmcData p)=>p.Tier;',
 snippet(s/'Homestead.cs','    internal static int Minimum',';')+'; }',
 snippet(c,'internal static class PlantOptions','    private int target;'),
 snippet(c,'    private static bool ValidSnapshot','    private void TickBeds'),
 snippet(p,'    private sealed record BenchLot','    private BenchLot benchOrder'),
 snippet(o,'    private sealed record Entry',';')+';',
 snippet(o,'    private List<Entry> Offers','    private void RefreshNative'),
 snippet(g/'Overview.cs','    private const int SoilStock',';')+'; }',
 snippet(g/'KitchenIngredients.cs','internal static class KitchenIngredients','    private static bool warned;'),
 snippet(g/'KitchenIngredients.cs','    private static Dictionary','    internal static void Install'),
 'internal static (string Common,string Choice) Pair(string id,string item)=>TryGrades(id,item,out var pair)?pair:default;',
 'internal static bool Includes(string id)=>Dishes.Contains(id); }',
 'internal static class PackArt {',
 snippet(g/'PackArt.cs','    internal const int RawPotato','    // Index the embedded'),
 'internal static IReadOnlyDictionary<string,int> Art=>Keys; }',
]))
