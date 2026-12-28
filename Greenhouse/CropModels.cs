using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Plot meshes are shared only within the current bunker. No native reference
    // escapes the scene. Materials follow the room's usual ownership rules.
    private readonly Dictionary<CropFile,PlantModel> plantModels=new();
    private sealed class PlantModel(CropFile key){
        internal readonly CropFile Key=key;
        internal int Users;
        internal readonly List<(Mesh Mesh,Material Skin)> Parts=new(2);
        internal void Release(){
            foreach(var (mesh,_) in Parts)if(mesh!=null)Obj.Destroy(mesh);
            Parts.Clear();
        }
    }
    private sealed class PlantLoad {
        internal CropFile.Data Data;
        internal byte[][] Leaves;
        internal byte[] Cherries;
        internal Exception Error;
    }

    private static Task<PlantLoad> ReadPlant(CropFile key,bool leaves,bool cherries){
        string root=Path.Combine(Plugin.Home,"Resources","Crops");
        return Task.Run(()=>{
            // The only thing a canceled request can leave behind is managed
            // data. No background code owns a room or creates Unity objects.
            byte[] Map(string name,int side){
                using var r=new BinaryReader(File.OpenRead(Path.Combine(root,name+".rgba")));
                if(SurfacePixels.Header(r)!=(side,side))throw new InvalidDataException(name);
                var pixels=GC.AllocateUninitializedArray<byte>(side*side*4);
                r.BaseStream.ReadExactly(pixels);
                return pixels;
            }
            try{
                var result=new PlantLoad{Data=key.Read(root)};
                if(leaves)result.Leaves=[Map("foliage",512),Map("relief",512),Map("cuticle",512)];
                if(cherries && result.Data.Parts.Any(p=>p.Surface==CropFile.Cherry))
                    result.Cherries=Map("cherries",256);
                return result;
            }catch(Exception ex){return new PlantLoad{Error=ex};}
        });
    }
    private static Il2CppStructArray<T> PlantArray<T>(ReadOnlySpan<byte> bytes) where T:unmanaged {
        var values=MemoryMarshal.Cast<byte,T>(bytes);
        var result=new Il2CppStructArray<T>(values.Length);
        values.CopyTo(result.AsSpan());
        return result;
    }
    private void UploadPlantPart(PlantModel model,byte[] data,CropFile.Part part){
        var skin=part.Surface switch{
            CropFile.Leaves=>produceSkin,CropFile.Cherry=>cherrySkin,_=>Bulb(part.Surface)
        };
        if(skin==null)throw new InvalidDataException("Missing crop surface");
        var mesh=new Mesh();
        model.Parts.Add((mesh,skin));
        mesh.name="GH "+model.Key.Name+" "+CropFile.MaterialName(part.Surface);
        int n=part.Count;
        if(n>=65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices=PlantArray<Vector3>(data.AsSpan(part.Position,n*12));
        mesh.normals=PlantArray<Vector3>(data.AsSpan(part.Normal,n*12));
        mesh.tangents=PlantArray<Vector4>(data.AsSpan(part.Tangent,n*16));
        mesh.uv=PlantArray<Vector2>(data.AsSpan(part.UV,n*8));
        var indices=part.Expanded==null
            ?PlantArray<int>(data.AsSpan(part.IndexOffset,part.IndexCount*4))
            :PlantArray<int>(MemoryMarshal.AsBytes(part.Expanded.AsSpan()));
        mesh.SetTriangles(indices,0,true);
        mesh.UploadMeshData(true);
    }
}
