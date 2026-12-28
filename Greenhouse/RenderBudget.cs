using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GreenhouseLab;

internal static class RenderBudget {
    internal static bool Low {get;private set;}
    internal static void Select(string mode){
        int vram=0,ram=0;
        try{vram=SystemInfo.graphicsMemorySize;ram=SystemInfo.systemMemorySize;}
        catch(Exception ex){Plugin.Journal.LogWarning("Graphics detection unavailable: "+ex.Message);}
        Low=SurfacePixels.Low(mode,vram,ram);
        Plugin.Journal.LogInfo($"Greenhouse graphics: {(Low?"Low":"Full")} (setting {mode}, GPU {vram} MB, RAM {ram} MB)");
    }

    // One transfer to the native array. Do not allocate a second large managed
    // array for each attribute and index stream during a mesh upload.
    internal static Il2CppStructArray<T> Native<T>(List<T> list) where T:unmanaged {
        var result=new Il2CppStructArray<T>(list.Count);
        CollectionsMarshal.AsSpan(list).CopyTo(result.AsSpan());
        return result;
    }
}
