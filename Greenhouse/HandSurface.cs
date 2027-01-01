using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace GreenhouseLab;

// GPU-ready mip chains from the same material charts used by the inspector.
// Read just this item, on demand, never decompress PNGs on the way to a bite.
// No external assets, dispatch jobs or persistent streams are required.
internal static class HandSurface {
    private static int Bytes(int side,int block){
        int sum=0;
        for(;side>0;side>>=1){
            int n=Math.Max(1,side>>2);
            sum+=n*n*block;
        }
        return sum;
    }
    private static readonly int Row=4+Bytes(512,8)+2*Bytes(256,16);
    private static Texture2D Upload(Stream s,int width,TextureFormat format,bool linear,bool low){
        int unit=format==TextureFormat.DXT1?8:16;
        if(low){s.Position+=width*width*unit/16;width/=2;}
        var buffer=new Il2CppStructArray<byte>(Bytes(width,unit));
        s.ReadExactly(buffer.AsSpan());
        var t=new Texture2D(width,width,format,true,linear,false);
        try{
            t.LoadRawTextureData(buffer);
            t.wrapMode=TextureWrapMode.Clamp;
            t.filterMode=FilterMode.Trilinear;
            t.Apply(false,true);
            return t;
        }catch{UnityEngine.Object.Destroy(t);throw;}
    }
    internal static bool Load(ModelAssets d,int key){
        int idx=key switch {
            >=12 and <=83=>key/10-1, >=101 and <=111=>key-93,
            >=202 and <=233=>key/10-1, _=>-1
        };
        if(idx<0 || !SystemInfo.SupportsTextureFormat(TextureFormat.BC5) ||
           !SystemInfo.SupportsTextureFormat(TextureFormat.DXT5) ||
           !SystemInfo.SupportsTextureFormat(TextureFormat.DXT1))return false;
        using var stream=typeof(HandSurface).Assembly.GetManifestResourceStream("Greenhouse.Meals");
        if(stream==null || stream.Length!=4+23*Row)return false;
        using var reader=new BinaryReader(stream);
        if(reader.ReadInt32()!=0x3148474E)return false;
        stream.Position=4+idx*Row;
        int common=key is >=101 and <=111?key:key/10*10+2;
        if(reader.ReadInt32()!=common)return false;
        bool low=RenderBudget.Low;
        try{
            d.Atlas=Upload(stream,512,TextureFormat.DXT1,false,low);
            d.Normal=Upload(stream,256,TextureFormat.BC5,true,low);
            d.Surface=Upload(stream,256,TextureFormat.DXT5,true,low);
            return true;
        }catch{
            if(d.Atlas!=null)UnityEngine.Object.Destroy(d.Atlas);
            if(d.Normal!=null)UnityEngine.Object.Destroy(d.Normal);
            if(d.Surface!=null)UnityEngine.Object.Destroy(d.Surface);
            d.Atlas=d.Normal=d.Surface=null;
            return false;
        }
    }
}
