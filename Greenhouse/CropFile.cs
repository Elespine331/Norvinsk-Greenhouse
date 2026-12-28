using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace GreenhouseLab;

// Shared by the offline baker and the client. Only immutable geometry data and
// file IO are used here. The worker has no Unity, IL2CPP or player references.
internal readonly record struct CropFile(int Crop,int Layout,int Phase,bool Low){
    private static readonly string[] Species=["tomato","beet","cabbage","potato","carrot","onion","dill","lettuce","cucumber"];
    private static readonly string[] Plots=["01A","01B","02A","02B","H1","H2"];
    private static readonly string[] Phases=["","sprout","leaves","flower","green","ready","rest","repeat-flower","repeat-green"];
    internal const int Leaves=0,Cherry=9;
    internal string Name=>$"{Species[Crop]}-{Plots[Layout]}-{Phases[Phase]}";
    internal string Relative=>Path.Combine(Low?"Low":"Full",Name+".glb");
    internal static Vector3 Origin(int slot)=>slot switch{
        4=>new(5.877f,.866f,18.124f),
        5=>new(8.729f,.798f,18.127f),
        _=>new((slot<2?5.82f:8.78f)+(slot%2==0?-.329f:.329f),.964f,15.56f)
    };
    internal static CropFile Select(int crop,int slot,int stage,bool repeat,bool low){
        if((uint)slot>=6 || (slot<4?(uint)crop>6:crop!=slot+3) || stage is <1 or >6)
            throw new InvalidDataException("Crop or stage does not match the plot");
        int phase=repeat && stage is 3 or 4?stage+4:stage;
        if(phase>=6 && crop is not (0 or 8))throw new InvalidDataException("Unexpected regrowth");
        // Alternating the two low-detail layouts puts identical plants on the
        // diagonal. Move the instance, never the vertices of a shared mesh.
        return new(crop,low && slot is 2 or 3?3-slot:slot,phase,low);
    }

    internal sealed record Part(int Surface,int Count,int Position,int Normal,int Tangent,int UV,
                                int IndexOffset,int IndexCount,int[] Expanded);
    internal sealed record Data(byte[] Bytes,Part[] Parts);
    internal static string MaterialName(int id)=>id switch{
        Leaves=>"Foliage",Cherry=>"Tomato",1=>"Beet",4=>"Carrot",5=>"Onion",
        _=>throw new InvalidDataException("Unknown crop material")
    };

    // A static GLB 2.0 subset with one identity node, contiguous float streams
    // and triangle lists. Ignore no transforms and follow no external URIs.
    internal Data Read(string root){
        using var file=new BinaryReader(File.OpenRead(Path.Combine(root,Relative)));
        static InvalidDataException Bad()=>new("Invalid greenhouse GLB");
        if(file.BaseStream.Length is <48 or >8388608 || file.ReadUInt32()!=0x46546c67 ||
           file.ReadInt32()!=2 || file.ReadInt32()!=file.BaseStream.Length)throw Bad();
        int jsonSize=file.ReadInt32();
        if(jsonSize is <4 or >131072 || jsonSize%4!=0 || file.ReadUInt32()!=0x4e4f534a)throw Bad();
        using var document=JsonDocument.Parse(file.ReadBytes(jsonSize));
        int length=file.ReadInt32();
        if(length<=0 || length%4!=0 || file.ReadUInt32()!=0x004e4942 ||
           length!=file.BaseStream.Length-file.BaseStream.Position)throw Bad();
        byte[] bytes=GC.AllocateUninitializedArray<byte>(length);
        file.BaseStream.ReadExactly(bytes);
        var json=document.RootElement;
        var buffers=json.GetProperty("buffers");var nodes=json.GetProperty("nodes");var meshes=json.GetProperty("meshes");
        static int Num(JsonElement el,string name,int fallback=0)=>el.TryGetProperty(name,out var v)?v.GetInt32():fallback;
        if(json.GetProperty("asset").GetProperty("version").GetString()!="2.0" || buffers.GetArrayLength()!=1 ||
           Num(buffers[0],"byteLength")!=length || buffers[0].TryGetProperty("uri",out _) ||
           nodes.GetArrayLength()!=1 || Num(nodes[0],"mesh",-1)!=0 || meshes.GetArrayLength()!=1 ||
           json.TryGetProperty("extensionsRequired",out _) || json.TryGetProperty("animations",out _))throw Bad();
        foreach(string transform in new[]{"matrix","rotation","translation","scale","skin","children"})
            if(nodes[0].TryGetProperty(transform,out _))throw Bad();
        var primitives=meshes[0].GetProperty("primitives");
        var access=json.GetProperty("accessors");var views=json.GetProperty("bufferViews");
        var materials=json.GetProperty("materials");
        int Block(JsonElement acc,string type,int component,int count,int width){
            var view=views[Num(acc,"bufferView",-1)];
            int offset=Num(view,"byteOffset"),size=Num(view,"byteLength"),skip=Num(acc,"byteOffset");
            if(Num(view,"buffer",-1)!=0 || Num(view,"byteStride",width)!=width ||
               offset<0 || skip<0 || size<0 || offset>length-size || skip>size-count*width ||
               (offset+skip)%Math.Min(width,4)!=0 || Num(acc,"count")!=count ||
               Num(acc,"componentType")!=component || acc.GetProperty("type").GetString()!=type ||
               acc.TryGetProperty("sparse",out _))throw Bad();
            return offset+skip;
        }
        int groups=primitives.GetArrayLength();
        if(groups is <1 or >2)throw Bad();
        var parts=new Part[groups];
        for(int i=0;i<groups;i++){
            var p=primitives[i];
            if(Num(p,"mode",4)!=4 || p.TryGetProperty("targets",out _))throw Bad();
            string name=materials[Num(p,"material",-1)].GetProperty("name").GetString();
            int surface=name=="Foliage"?Leaves:Crop==0?Cherry:Crop;
            if(surface is not (0 or 1 or 4 or 5 or 9) || name!=MaterialName(surface) ||
               (i>0 && parts[0].Surface==surface))throw Bad();
            var a=p.GetProperty("attributes");
            int count=Num(access[Num(a,"POSITION",-1)],"count");
            if(count is <3 or >120000)throw Bad();
            int Channel(string field,string type,int stride){
                int start=Block(access[Num(a,field,-1)],type,5126,count,stride);
                var values=MemoryMarshal.Cast<byte,float>(bytes.AsSpan(start,count*stride));
                foreach(float f in values)if(!float.IsFinite(f)||MathF.Abs(f)>8)throw Bad();
                return start;
            }
            var indices=access[Num(p,"indices",-1)];
            int n=Num(indices,"count"),format=Num(indices,"componentType");
            if(n is <3 or >600000 || n%3!=0 || format is not (5123 or 5125))throw Bad();
            int width=format==5123?2:4;
            int offset=Block(indices,"SCALAR",format,n,width);
            var span=bytes.AsSpan(offset,n*width);
            // Standard bakes already use 32-bit indices. Only a 16-bit
            // editor export needs an extra buffer before the Unity upload.
            int[] expanded=null;
            ReadOnlySpan<int> triangles;
            if(width==4)triangles=MemoryMarshal.Cast<byte,int>(span);
            else{
                expanded=GC.AllocateUninitializedArray<int>(n);
                var shortIndices=MemoryMarshal.Cast<byte,ushort>(span);
                for(int j=0;j<n;j++)expanded[j]=shortIndices[j];
                triangles=expanded;
            }
            foreach(int index in triangles)if((uint)index>=count)throw Bad();
            parts[i]=new(surface,count,Channel("POSITION","VEC3",12),Channel("NORMAL","VEC3",12),
                         Channel("TANGENT","VEC4",16),Channel("TEXCOORD_0","VEC2",8),offset,n,expanded);
        }
        if(!parts.Any(p=>p.Surface==Leaves))throw Bad();
        return new(bytes,parts);
    }
}
