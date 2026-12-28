using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Stream the large, shared room finishes during the shell stability check.
    // No geometry, colliders or native scene state are touched until Open().
    private static readonly string[] LargeMaps=[
        "beds_d","beds_n","beds_m","doors_d","doors_n","doors_m",
        "drive_d","drive_n","drive_m","hood_d","hood_n","hood_m",
        "liner_d","liner_n","liner_m","pressure_d","pressure_n","pressure_m",
        "engraved_d","engraved_n","engraved_m","turned_d","turned_n","turned_m",
        "concrete_d","concrete_n","earth_d","earth_n","inox_d","inox_n",
        "paint_d","paint_n","polymer_d","polymer_n","steel_d","steel_n"
    ];
    private sealed class SurfaceStream(bool low){
        // One worker, one staging buffer plus one native scratch array per size.
        // Abandoning a pending scene drops these after at most one read.
        internal readonly byte[] Buffer=new byte[low?2<<20:8<<20];
        internal readonly Dictionary<int,Il2CppStructArray<Color32>> Scratch=new();
        internal Task<(int W,int H,bool Reduced)> Next;
        internal int Index;
        internal void Start(string id,string path){
            Next=Task.Run(()=>{
                try{
                    using var reader=new BinaryReader(File.OpenRead(path));
                    var (w,h)=SurfacePixels.Header(reader);
                    bool reduce=SurfacePixels.Reduce(id,w,h,low);
                    SurfacePixels.Read(reader.BaseStream,w,h,reduce,Buffer);
                    return (w,h,reduce);
                }catch(Exception){
                    // Let the existing per-material fallback handle a missing or
                    // malformed file, including installs with older textures.
                    return (0,0,false);
                }
            });
        }
    }
    private SurfaceStream stream;
    internal bool Preparing=>stream!=null;
    internal bool IsShell(Transform candidate)=>shell!=null && shell==candidate && shell.gameObject.activeInHierarchy;
    internal void StartSurfaces(){
        stream=new SurfaceStream(RenderBudget.Low);
        stream.Start(LargeMaps[0],SurfacePath(LargeMaps[0]));
    }
    internal void PumpSurfaces(){
        var work=stream;
        if(work==null||!work.Next.IsCompleted)return;
        var (w,h,reduce)=work.Next.GetAwaiter().GetResult();
        if(w>0){
            int size=reduce?w*h/4:w*h;
            if(!work.Scratch.TryGetValue(size,out var array))
                work.Scratch[size]=array=new Il2CppStructArray<Color32>(size);
            work.Buffer.AsSpan(0,size*4).CopyTo(MemoryMarshal.AsBytes(array.AsSpan()));
            UploadSurface(LargeMaps[work.Index],w,h,reduce,array);
        }
        if(++work.Index==LargeMaps.Length){stream=null;return;}
        string id=LargeMaps[work.Index];
        work.Start(id,SurfacePath(id));
    }
    internal void CancelSurfaces(){
        stream=null;
        foreach(var tex in textures.Values)if(tex!=null)Obj.Destroy(tex);
        textures.Clear();
    }
}
