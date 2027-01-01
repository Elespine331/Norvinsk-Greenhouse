"""Extract the client UI state machines without starting Unity, SPT or the plugin.
Run python -B Tests/VisitUI/isolate.py <isolated-output-dir>, then
dotnet run --project <isolated-output-dir>/Lifecycle.csproj -c Release.
Reads the real item archives. Drawing, input, navigation and model attachment use
stand-ins. This suite cannot establish visual timing or live market behavior.
"""
from pathlib import Path as P
from shutil import copyfile
import sys
root=P(__file__).resolve().parent
src=root.parents[1]
g=src/'Greenhouse'
if len(sys.argv)!=2: raise SystemExit('Usage: python isolate.py <isolated-output-directory>')
dest=P(sys.argv[1]).resolve()
if dest in (g,root,src): raise SystemExit('Use a separate output directory')
dest.mkdir(exist_ok=True,parents=True)
def part(name,a,b=None):
 s=(g/(name+'.cs')).read_text(encoding='utf-8-sig')
 i=s.index(a)
 return s[i:s.index(b,i)] if b else s[i:]
def write(k,s): (dest/k).write_text(s,encoding='utf8')
copyfile(g/'FarmSpecies.cs',dest/'FarmSpecies.cs')
copyfile(g/'MarketVisit.cs',dest/'MarketVisit.cs')
copyfile(g/'ProductionBadge.cs',dest/'ProductionBadge.cs')
for p in ('Doubles','Exercises','BadgeCases'):
 copyfile(root/(p+'.cs'),dest/(p+'.cs'))
rs='\n'.join(l for l in (g/'Greenhouse.csproj').read_text().splitlines() if 'EmbeddedResource Include="Foundry' in l and '.ghp' in l)
write('Lifecycle.csproj','''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>
<NuGetAudit>false</NuGetAudit><RestoreSources>$(MSBuildProjectDirectory)</RestoreSources>
<NoWarn>CS0649;CS0414</NoWarn></PropertyGroup><ItemGroup>
'''+rs.replace('Include="Foundry','Include="'+(g/'Foundry').as_posix()).replace('\\','/')+'''</ItemGroup></Project>''')
write('Pieces.cs','''using EFT.Hideout;
using UnityEngine;
using UnityEngine.UI;
namespace GreenhouseLab;
internal static partial class TomatoPack {
''' +part('TomatoPack','    private const string Regular','    internal sealed class Display')+
 part('TomatoPack','    private sealed class Inspection','    private static void Install')+
 part('TomatoPack','    private static void Release','    private readonly record struct Berry')+'''}
internal static partial class PackArt {
'''+part('PackArt','    internal const int RawPotato','    // Index the embedded')+'''
    private readonly record struct Slice(string Resource,long Position,int Length);
    private static bool initialized;
    private static int uiThread;
    private static Dictionary<int,Entry> entries;
'''+part('PackArt','    private sealed class Entry','    private static Dictionary<int,Entry> entries')+
part('PackArt','    private static Entry ReadEntry','            var target=AccessTools')+'''
        }catch{throw;}
    }
'''+part('PackArt','    internal static bool CanPreview','    // A temporary')+'''
}
internal sealed partial class Room {
''' +part('GreenhouseRail','    private float checkGymAt;', '    private Sprite PlantSprite')+'''
    private static void Icon(SlotCell c,SlotState s,bool locked){
''' +part('SlotRail','            if(c.IconCrop!=s.Crop)','            string crop=locked?')+'''
    }
}''')
# Check the creation order and that only the greenhouse clone takes these paths.
early=part('OverviewView','    private void ShowProduction','    private static void ShowStaticBadge')
assert early.index('DrawSlots(n,true)')<early.index('panel.Show(')
rail=part('SlotRail','    private void CreateSlots','    private static void InvalidateRows')
assert '63,63,Color.clear)' in rail and 'cell.Icon.enabled=false;' in rail
assert 'edge!=null&&edge.sprite!=null' in rail
assert 'art.anchorMin=art.anchorMax=art.pivot=new Vector2(.5f,.5f);' in rail
assert 'art.anchoredPosition=Vector2.zero;' in rail and 'cell.Icon.preserveAspect=true;' in rail
assert 'ProductionBadge.Read(snap)' in part('Overview','    private void BoardSnapshot','    private void ToggleBoard')
assert 'DrawPlantProduction(icon,panel==greenhousePin||panel==nativeRail)' in part('GreenhousePin','    private void DressPlantPanel','    private void SelectPlantPin')
assert 'ReleaseGymMasks();' in part('GreenhouseRail','    private void DropRail','    private void SelectPlantRail')
board=part('Overview','    private void BoardFrame','    private int layoutWidth')
assert board.index('HoldForMarket(')<board.index('ToggleBoard(false)')
assert 'BindPurchase(n,item);' in part('OverviewView','    private void BindRows','    private void RevealBed')
assert part('OverviewView','    private static void ResetProduction').count('ReleasePurchases(n);')==2
# Slot, propagation and recipe actions only change UI state. An actual facility
# entry owns the camera until exit, even while the flea market covers the UI.
view=part('GreenhouseView','    private void ShowBedView','    private void HideBedView')
assert 'focused' not in view and 'benchPage' not in view and 'Layout.World(' in view
for handler in (part('SlotRail','    private void SelectSlot','    private void DrawSlots'),
                part('PropagationClient','    private void SwitchDesk','    private void BenchAction'),
                part('OverviewView','    private void ClickNative','    private bool MayTend')):
 assert 'ShowBedView(' not in handler and 'HideBedView(' not in handler
assert 'ShowBedView();' in part('Overview','    private void ToggleBoard','    private static bool EscapeBoard')
market=part('MarketVisit','    private bool HoldForMarket')
assert 'ShowBedView(' not in market and 'HideBedView(' not in market
print('Source wiring and order checks passed.')
