using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GreenhouseLab;

// Build the two door openings in memory using the local installation.
internal static class LocalGeometry {
    internal static Mesh Load(Mesh original,bool openWetBay=false){
        string id=original.name;
        if(id!=Path.GetFileName(id)) throw new InvalidDataException("Unknown mesh");
        using var r=new BinaryReader(WallOpenings.Build(Application.dataPath,id,openWetBay));
        int format=id is "Basement_Room_LOD0" or "Basement_Room_SHADOW_LOD0"
            or "Basement_Room_BALLISTIC_concrete" or "Basement_Room_COLLIDER" ? 0x324d4847 : 0x314d4847;
        if(r.ReadInt32()!=format || r.ReadInt32()!=original.vertexCount)
            throw new InvalidDataException("Unexpected mesh in this build of EFT: "+id);
        int n=r.ReadInt32(),mask=r.ReadInt32(),groups=r.ReadInt32();
        if(n<3 || n>65534 || (mask&~31)!=0 || groups!=original.subMeshCount || groups>128)
            throw new InvalidDataException("Unexpected layout: "+id);
        var v=new Vector3[n];var normal=new Vector3[n];var tangents=new Vector4[n];
        var uv=new Vector2[n];var uv2=new Vector2[n];var color=new Color[n];
        float F()=>r.ReadSingle();
        for(int i=0;i<n;i++){
            v[i]=new(F(),F(),F());
            if((mask&1)!=0)normal[i]=new(F(),F(),F());
            if((mask&2)!=0)tangents[i]=new(F(),F(),F(),F());
            if((mask&4)!=0)uv[i]=new(F(),F());
            if((mask&8)!=0)uv2[i]=new(F(),F());
            if((mask&16)!=0)color[i]=new(F(),F(),F(),F());
        }
        var copy=new Mesh{name="GH "+id};
        try {
            copy.vertices=v;
            if((mask&1)!=0)copy.normals=normal;
            if((mask&2)!=0)copy.tangents=tangents;
            if((mask&4)!=0)copy.uv=uv;
            if((mask&8)!=0)copy.uv2=uv2;
            if((mask&16)!=0)copy.colors=color;
            copy.subMeshCount=groups;
            for(int g=0;g<groups;g++){
                int count=r.ReadInt32();
                if(count<0 || count>2000000 || count%3!=0) throw new InvalidDataException("Bad index count");
                var tri=new int[count];
                for(int j=0;j<count;j++){
                    tri[j]=r.ReadInt32();
                    if((uint)tri[j]>=n)throw new InvalidDataException("Bad index");
                }
                copy.SetTriangles((Il2CppStructArray<int>)tri,g,false);
            }
            copy.RecalculateBounds();
            if((copy.bounds.size-original.bounds.size).magnitude>.35f)throw new InvalidDataException("Geometry bounds changed for "+id+" "+copy.bounds.size+" / "+original.bounds.size);
            return copy;
        } catch {UnityEngine.Object.Destroy(copy);throw;}
    }
}
