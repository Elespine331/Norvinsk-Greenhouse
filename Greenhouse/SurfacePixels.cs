using System.Runtime.InteropServices;

namespace GreenhouseLab;

// Pure file/CPU work. The worker never touches an IL2CPP object, even during shutdown.
internal static class SurfacePixels {
    internal static bool Low(string mode,int vram,int ram)=>
        string.Equals(mode,"Low",StringComparison.OrdinalIgnoreCase) ||
        (!string.Equals(mode,"Full",StringComparison.OrdinalIgnoreCase) &&
         (vram is >0 and <=4096 || ram is >0 and <=16384));

    internal static bool Reduce(string id,int w,int h,bool low)=>
        low && w*h>=1024*1024 && ((w|h)&1)==0 &&
        (id.EndsWith("_d",StringComparison.Ordinal)||id.EndsWith("_n",StringComparison.Ordinal)||id.EndsWith("_m",StringComparison.Ordinal));

    internal static (int W,int H) Header(BinaryReader reader){
        int w=reader.ReadInt32(),h=reader.ReadInt32();
        if(w<=0||h<=0||w>2048||h>1024||reader.BaseStream.Length!=w*h*4+8)
            throw new InvalidDataException("Greenhouse surface dimensions");
        return (w,h);
    }

    // Read two rows at a time. Sum each channel in its own lane, including alpha
    // (gloss). Never materialize the full 8 MiB source in the low preset.
    internal static void Read(Stream file,int w,int h,bool reduce,Span<byte> target){
        if(!reduce){file.ReadExactly(target[..(w*h*4)]);return;}
        var output=MemoryMarshal.Cast<byte,uint>(target[..(w*h)]);
        Span<uint> rows=stackalloc uint[2*w];
        int i=0;
        for(int y=0;y<h;y+=2){
            file.ReadExactly(MemoryMarshal.AsBytes(rows));
            for(int x=0;x<w;x+=2){
                uint a=rows[x],b=rows[x+1],c=rows[w+x],d=rows[w+x+1];
                const uint mask=0xff00ff,round=0x20002;
                uint rb=(a&mask)+(b&mask)+(c&mask)+(d&mask)+round;
                uint ga=((a>>8)&mask)+((b>>8)&mask)+((c>>8)&mask)+((d>>8)&mask)+round;
                output[i++]=((rb>>2)&mask)|(((ga>>2)&mask)<<8);
            }
        }
    }
}
