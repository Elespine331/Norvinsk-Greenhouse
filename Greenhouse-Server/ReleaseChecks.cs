using System.Reflection;
using Path = System.IO.Path;

namespace Norvinsk.Harvest;

internal static class ReleaseChecks
{
    // Diagnostics only. Do not load DLLs or edit any mod's files.
    internal static void WarnConflicts(Assembly current, Action<string> warn)
    {
        const string extensions = "HideoutExtensions.Server";
        var loaded = AppDomain.CurrentDomain.GetAssemblies();
        var ours = current.GetName().Name;
        var other = loaded.Any(a => a.GetName().Name == extensions);
        var duplicate = loaded.Any(a => a != current && a.GetName().Name == ours);
        var folder = Path.GetDirectoryName(current.Location);
        if (!string.IsNullOrEmpty(folder))
        {
            foreach (string file in Directory.EnumerateFiles(folder, "*.dll"))
            {
                if (string.Equals(file, current.Location, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var name = AssemblyName.GetAssemblyName(file).Name;
                    duplicate |= name == ours;
                    other |= name == extensions;
                }
                catch (BadImageFormatException) { } // Native library
            }
        }
        if (duplicate)
            warn("[Norvinsk Greenhouse] Multiple Norvinsk.Harvest DLLs detected. Keep only the current server DLL in user/mods and move old copies outside user/mods.");
        if (other)
            warn("[Norvinsk Greenhouse] HideoutExtensions.Server detected. Both mods can affect hideout production. Check greenhouse and Gym recipes for conflicts.");
    }
}
