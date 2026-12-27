using System.Diagnostics;
using System.Globalization;
using System.Reflection;

namespace GreenhouseLab;

// Read PE metadata once. A launcher, a stripped executable or contradictory
// version resources are not positive evidence that the game is incompatible.
internal static class ReleaseGuard {
    internal const int TargetBuild=48982;
    internal const string ExtensionId="jrs.hideoutextensions";
    internal const string Duplicate="检测到多份温室客户端。请先退出游戏并备份，只在 BepInEx/plugins/NorvinskGreenhouse 保留一套客户端。";
    internal const string Extension="Hideout Extensions 与温室共用健身区后墙。请先备份存档，参照卸载说明将两个模组分开安装。";
    internal const string MissingPath="无法定位温室客户端。请将完整客户端安装到 BepInEx/plugins/NorvinskGreenhouse 后重启。";

    internal static int? ParseBuild(string fileVersion,string productVersion){
        // EFT 48982 uses FileVersion 1.3.5.48982 and ProductVersion
        // 1.3.5.1-48982-<commit>. ProductPrivatePart is the patch (1).
        int? file=Version.TryParse(fileVersion,out var v) && v.Revision is >=10000 and <65535?v.Revision:null;
        int? product=null;
        var parts=productVersion?.Split('-',3);
        if(parts is {Length:>=2} && Version.TryParse(parts[0],out var p) && p.Revision>=0 &&
           int.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out int build) && build is >=10000 and <65535)
            product=build;
        if(file.HasValue && product.HasValue && file!=product)return null;
        return file??product;
    }
    internal static int? ReadBuild(string executable){
        if(string.IsNullOrEmpty(executable) ||
           !string.Equals(Path.GetFileName(executable),"EscapeFromTarkov.exe",StringComparison.OrdinalIgnoreCase))return null;
        try{
            var v=FileVersionInfo.GetVersionInfo(executable);
            return ParseBuild(v.FileVersion,v.ProductVersion);
        }catch(Exception){return null;}
    }

    // A second file with the same GUID may never appear in Chainloader.Plugins.
    // Read assembly identities without loading any plugin code. A renamed copy
    // still counts, while disabled backups and unrelated DLLs do not.
    internal static string CheckPlugins(string root,string current,IEnumerable<string> loaded,Action<string> warn){
        if(string.IsNullOrWhiteSpace(root)||string.IsNullOrWhiteSpace(current)||
           !Path.IsPathFullyQualified(root)||!Path.IsPathFullyQualified(current))return MissingPath;
        var ids=new HashSet<string>(loaded??Array.Empty<string>(),StringComparer.OrdinalIgnoreCase);
        bool extension=ids.Contains(ExtensionId),duplicate=false;
        bool interiors=ids.Contains("jrs.hideoutinteriors"),k9=ids.Contains("jrs.k9companion");
        var options=new EnumerationOptions{
            RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint,
            MatchCasing=MatchCasing.CaseInsensitive
        };
        var compare=StringComparer.OrdinalIgnoreCase;
        try{
            current=Path.GetFullPath(current);
            foreach(string path in Directory.EnumerateFiles(Path.GetFullPath(root),"*.dll",options)){
                if(compare.Equals(path,current))continue;
                string name;
                try{name=AssemblyName.GetAssemblyName(path).Name;}
                catch(BadImageFormatException){continue;} // native library
                catch(Exception e) when(e is IOException or UnauthorizedAccessException){
                    warn($"无法读取插件标识 {path} ({e.Message})");continue;
                }
                if(compare.Equals(name,"Greenhouse.Lab")||compare.Equals(name,"NorvinskGreenhouse")){
                    duplicate=true;
                    warn("温室客户端副本 "+path);
                }else if(compare.Equals(name,"HideoutExtensions")){
                    extension=true;
                    warn("Hideout Extensions "+path);
                }else if(compare.Equals(name,"HideoutInteriors"))interiors=true;
                else if(compare.Equals(name,"K9Companion"))k9=true;
            }
        }catch(Exception e){
            warn("无法检查插件目录 "+e.Message);
            return MissingPath;
        }
        if(interiors)warn("检测到 Hideout Interiors，建议保留健身区沙袋和地垫的原位，检查门口通行。");
        if(k9)warn("检测到 K9 Companion，请核对其版本与扩建依赖。需要 Hideout Extensions 的版本无法与温室共用走廊。");
        if(duplicate && extension)return Duplicate+" "+Extension;
        return duplicate?Duplicate:extension?Extension:null;
    }
}
