using System;
using System.Buffers.Binary;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Object=UnityEngine.Object;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

// The held dish contains two disjoint vertex ranges, plus a procedural lid
// for tins. Keep the original source order within each range. The archive
// contains little-endian XYZUV floats, UInt16 indices, then optional UV2 bytes.
internal static class MealSurface {
    internal static bool Applies(int key)=>key is 32 or 33 or 101 or >=103 and <=111;

    // Called only on a cache miss. The stream is private to the caller's
    // archive slice, positioned just past the two validated Int32 counts.
    internal static Mesh[] Read(int key,Stream stream,int n,int m,V x,V y,V z,bool contact){
        int edge=key switch {
            32 or 33=>2826,107=>6162,106=>2881,110=>2879,>=108 and <=111=>2579,_=>2581
        };
        if(!Applies(key)||n<=edge||n>65535||m<6||m%3!=0)
            throw new InvalidDataException("Dish geometry "+key);
        // A multiple of both 20 (one vertex) and 6 (one triangle).
        Span<byte> block=stackalloc byte[3840];
        var vessel=new Part(edge);
        var filling=new Part(n-edge);
        vessel.ReadVertices(stream,block,x,y,z);
        filling.ReadVertices(stream,block,x,y,z);

        // 48982 Borscht.ghp has 10,576 vessel triangles. The fast path
        // skips the counting pass only for the corresponding header.
        // The writing pass still validates every vertex, side and total.
        int firstCount=key==107 && n==30558 && m==141996
            ?31728:CountVesselIndices(stream,block,m,edge);
        if(firstCount<=0||firstCount>=m||firstCount%3!=0)
            throw new InvalidDataException("Dish index split "+key);
        vessel.Faces=new Il2CppStructArray<int>(firstCount);
        filling.Faces=new Il2CppStructArray<int>(m-firstCount);
        ReadTriangles(stream,block,m,edge,n,V.Dot(V.Cross(x,y),z)<0,
                      vessel.Faces.AsSpan(),filling.Faces.AsSpan());
        if(contact){
            vessel.ReadContacts(stream,block);
            filling.ReadContacts(stream,block);
        }

        // Only create Unity objects after the data have passed validation.
        var parts=new Mesh[key is 32 or 33?2:3];
        try{
            parts[0]=new Mesh();
            vessel.Upload(parts[0],"GH dish "+key);
            parts[1]=new Mesh();
            filling.Upload(parts[1],"GH serving "+key);
            if(parts.Length==3)parts[2]=TinLid.Build(key,parts[0].bounds,parts[1].bounds);
            return parts;
        }catch{
            foreach(var mesh in parts)if(mesh!=null)Object.Destroy(mesh);
            throw;
        }
    }

    // Count by the first index of each triangle, without assuming the
    // archive groups all vessel triangles before the food. Entry.Mesh.Open
    // already relies on a seekable stream. Reading malformed data aborts.
    private static int CountVesselIndices(Stream stream,Span<byte> block,int remaining,int edge){
        long start=stream.Position;
        int first=0;
        while(remaining>0){
            int count=Math.Min(remaining,block.Length/2);
            var bytes=block[..(2*count)];
            stream.ReadExactly(bytes);
            for(int j=0;j<bytes.Length;j+=6)
                if(BinaryPrimitives.ReadUInt16LittleEndian(bytes[j..])<edge)first+=3;
            remaining-=count;
        }
        stream.Position=start;
        return first;
    }

    private static void ReadTriangles(Stream stream,Span<byte> block,int remaining,int edge,
                                      int n,bool mirror,Span<int> first,Span<int> second){
        int left=0,right=0;
        while(remaining>0){
            int count=Math.Min(remaining,block.Length/2);
            var bytes=block[..(2*count)];
            stream.ReadExactly(bytes);
            for(int j=0;j<bytes.Length;j+=6){
                int a=BinaryPrimitives.ReadUInt16LittleEndian(bytes[j..]);
                int b=BinaryPrimitives.ReadUInt16LittleEndian(bytes[(j+2)..]);
                int c=BinaryPrimitives.ReadUInt16LittleEndian(bytes[(j+4)..]);
                if(mirror)(b,c)=(c,b);
                if(a<edge){
                    if(b>=edge||c>=edge||left>first.Length-3)
                        throw new InvalidDataException("Dish vessel index");
                    first[left++]=a;first[left++]=b;first[left++]=c;
                }else{
                    if(a>=n||b<edge||c<edge||b>=n||c>=n||right>second.Length-3)
                        throw new InvalidDataException("Dish filling index");
                    second[right++]=a-edge;second[right++]=b-edge;second[right++]=c-edge;
                }
            }
            remaining-=count;
        }
        if(left!=first.Length||right!=second.Length)
            throw new InvalidDataException("Dish index totals");
    }

    private sealed class Part {
        private readonly int size;
        private readonly Il2CppStructArray<Vector3> positions;
        private readonly Il2CppStructArray<Vector2> uv;
        private Il2CppStructArray<Vector2> contacts;
        internal Il2CppStructArray<int> Faces;

        internal Part(int count){
            size=count;
            positions=new Il2CppStructArray<Vector3>(count);
            uv=new Il2CppStructArray<Vector2>(count);
        }
        internal void ReadVertices(Stream stream,Span<byte> block,V x,V y,V z){
            var xyz=positions.AsSpan();
            var tex=uv.AsSpan();
            int at=0;
            while(at<size){
                int count=Math.Min(size-at,block.Length/20);
                var bytes=block[..(count*20)];
                stream.ReadExactly(bytes);
                for(int j=0;j<bytes.Length;j+=20){
                    var p=BinaryPrimitives.ReadSingleLittleEndian(bytes[j..])*x+
                          BinaryPrimitives.ReadSingleLittleEndian(bytes[(j+4)..])*y+
                          BinaryPrimitives.ReadSingleLittleEndian(bytes[(j+8)..])*z;
                    xyz[at]=new(){x=p.X,y=p.Y,z=p.Z};
                    tex[at]=new(){x=BinaryPrimitives.ReadSingleLittleEndian(bytes[(j+12)..]),
                                        y=BinaryPrimitives.ReadSingleLittleEndian(bytes[(j+16)..])};
                    at++;
                }
            }
        }
        internal void ReadContacts(Stream stream,Span<byte> block){
            contacts=new Il2CppStructArray<Vector2>(size);
            var values=contacts.AsSpan();
            int at=0;
            while(at<size){
                int count=Math.Min(size-at,block.Length);
                var bytes=block[..count];
                stream.ReadExactly(bytes);
                for(int j=0;j<count;j++)values[at++]=new(){x=bytes[j]/255f,y=.5f};
            }
        }
        internal void Upload(Mesh mesh,string name){
            mesh.name=name;
            mesh.vertices=positions;
            mesh.uv=uv;
            if(contacts!=null)mesh.uv2=contacts;
            mesh.SetTriangles(Faces,0,true);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
        }
    }
}
