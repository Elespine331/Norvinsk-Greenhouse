using System.Security.Cryptography;

namespace GreenhouseLab;

// Clip only the installed game's walls, in memory. Neither the original
// mesh streams nor generated wall geometry are part of the distribution.
internal static partial class WallOpenings {
    private sealed record Layout(int Indices, int[] Groups, int Vertices, bool External,
        int Count, int Stride, string Fingerprint, double[] Basis);
    private sealed record Box(double[] Low, double[] High);
    private static readonly Box Door=new([6.68,.009,12.635],[7.92,2.29,13.32]);
    private static readonly Box Hydro=new([6.68,.009,16.22],[7.92,2.25,16.47]);
    private static readonly Box Ceiling=new([1.65,2.35,13.24],[13.32,11,16.30]);

    // Ordinary basement only. The second opening ends on the partition
    // centrelines and intersects only the overhead plane at Y=3.111.
    internal const float WetLeft=5.256f,WetRight=9.344f,WetFront=16.41f,WetBack=20.505f;
    private static readonly Box WetCeiling=new([WetLeft,3.08,WetFront],[WetRight,3.14,WetBack]);

    private static byte[] Read(string file,int offset,int size){
        using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete);
        if(stream.Length < (long)offset+size) throw new InvalidDataException("Incomplete game data for EFT 48982.");
        stream.Position=offset;
        byte[] bytes=new byte[size];
        stream.ReadExactly(bytes);
        return bytes;
    }

    internal static Stream Build(string gameData,string name,bool openWetBay=false){
        var l=Describe(name);
        string file=Path.Combine(gameData,"sharedassets161.assets");
        var index=Read(file,l.Indices,l.Groups.Sum()*2);
        var data=Read(l.External ? file+".resS":file,l.Vertices,l.Count*l.Stride);
        using(var check=IncrementalHash.CreateHash(HashAlgorithmName.SHA256)){
            check.AppendData(index);
            check.AppendData(data);
            if(Convert.ToHexString(check.GetHashAndReset())!=l.Fingerprint)
                throw new InvalidDataException("Unsupported or modified EFT 48982 data for "+name+". No wall changes applied.");
        }
        // In-memory rows start with world xyz, followed by local xyz, normal,
        // tangent, then UVs and colour if present. Keep interpolation in double.
        int mask=l.Stride switch {108=>31, 48 or 36=>7, _=>3};
        int width=mask switch {31=>21,7=>15,_=>13};
        var rows=new List<double[]>(l.Count+128);
        var basis=l.Basis;
        for(int v=0; v<l.Count; v++){
            int off=v*l.Stride;
            var row=new double[width];
            for(int c=0;c<3;c++) row[c+3]=BitConverter.ToSingle(data,off+c*4);
            for(int c=0;c<3;c++) row[c]=(row[3]*basis[3+c]+row[4]*basis[6+c]+row[5]*basis[9+c])+basis[c];
            if(l.Stride is 28 or 36){
                // Binary16 normals have a fourth padding channel.
                for(int c=0;c<7;c++)row[6+c]=(double)BitConverter.ToHalf(data,off+12+2*(c<3?c:c+1));
            }else{
                for(int c=0;c<7;c++)row[6+c]=BitConverter.ToSingle(data,off+12+4*c);
            }
            if(mask==7){
                row[13]=BitConverter.ToSingle(data,off+l.Stride-8);
                row[14]=BitConverter.ToSingle(data,off+l.Stride-4);
            }else if(mask==31){
                for(int c=0;c<4;c++){
                    row[13+c]=BitConverter.ToSingle(data,off+44+c*4);
                    row[17+c]=data[off+40+c]/255d;
                }
            }
            rows.Add(row);
        }

        List<int>[] groups=new List<int>[l.Groups.Length];
        int offset=0;
        for(int g=0;g<groups.Length;g++){
            groups[g]=new List<int>(l.Groups[g]);
            for(int i=0;i<l.Groups[g];i++,offset+=2)
                groups[g].Add(BitConverter.ToUInt16(index,offset));
        }
        bool basement=name.StartsWith("Basement_Room_",StringComparison.Ordinal);
        if(Cut(rows,groups,name=="Hideout_Stub_LOD0"?Ceiling:Door)==0 ||
           (openWetBay && (name!="Hideout_Stub_LOD0" || Cut(rows,groups,WetCeiling)==0)) ||
           (basement && Cut(rows,groups,Hydro)!=2) || rows.Count>=65535)
            throw new InvalidDataException("Unexpected hideout wall layout: "+name);
        var result=new MemoryStream(32+rows.Count*(width-3)*4+index.Length*2+2048);
        using(var w=new BinaryWriter(result,System.Text.Encoding.UTF8,true)){
            w.Write(basement?0x324d4847:0x314d4847);
            w.Write(l.Count);w.Write(rows.Count);w.Write(mask);w.Write(groups.Length);
            foreach(var vertex in rows)
                for(int i=3;i<width;i++) w.Write((float)vertex[i]);
            foreach(var g in groups){
                w.Write(g.Count);
                foreach(int i in g) w.Write(i);
            }
        }
        result.Position=0;
        return result;
    }

    // A triangle may have several disjoint surviving fragments. Split against
    // each plane and carry only the interior polygon into the following plane.
    private static int Cut(List<double[]> rows,List<int>[] groups,Box box){
        int cuts=0;
        for(int g=0;g<groups.Length;g++){
            var input=groups[g];
            var output=new List<int>(input.Count+48);
            for(int k=0;k<input.Count;k+=3){
                var a=rows[input[k]];var b=rows[input[k+1]];var c=rows[input[k+2]];
                bool outside=false;
                for(int d=0;d<3;d++){
                    if(Math.Max(a[d],Math.Max(b[d],c[d]))<=box.Low[d] ||
                       Math.Min(a[d],Math.Min(b[d],c[d]))>=box.High[d]){outside=true;break;}
                }
                if(!outside){
                    List<double[]> inside=[a,b,c];
                    var fragments=new List<List<double[]>>(6);
                    for(int p=0;p<6 && inside.Count>0;p++){
                        int axis=p/2;
                        int sign=p%2==0?1:-1;
                        double value=sign==1 ? box.Low[axis]:box.High[axis];
                        var keep=new List<double[]>();
                        var rest=new List<double[]>();
                        var prev=inside[^1];
                        foreach(var cur in inside){
                            double da=sign*(prev[axis]-value),db=sign*(cur[axis]-value);
                            if((da>0)!=(db>0)){
                                double t=da/(da-db);
                                var point=new double[prev.Length];
                                for(int i=0;i<point.Length;i++)point[i]=prev[i]+(cur[i]-prev[i])*t;
                                point[axis]=value;
                                keep.Add(point);rest.Add(point);
                            }
                            (db>0?rest:keep).Add(cur);
                            prev=cur;
                        }
                        if(keep.Count>2)fragments.Add(keep);
                        inside=rest;
                    }
                    if(inside.Count>=3){
                        cuts++;
                        foreach(var poly in fragments)
                            for(int j=1;j+1<poly.Count;j++){
                                var u=poly[0];var v=poly[j];var w=poly[j+1];
                                if(IsFlat(u,v,w))continue;
                                output.Add(rows.Count);rows.Add(u);
                                output.Add(rows.Count);rows.Add(v);
                                output.Add(rows.Count);rows.Add(w);
                            }
                        continue;
                    }
                }
                output.Add(input[k]); output.Add(input[k+1]); output.Add(input[k+2]);
            }
            groups[g]=output;
        }
        return cuts;
    }

    private static bool IsFlat(double[] a,double[] b,double[] c){
        double x=b[0]-a[0],y=b[1]-a[1],z=b[2]-a[2];
        double u=c[0]-a[0],v=c[1]-a[1],w=c[2]-a[2];
        double i=y*w-z*v,j=z*u-x*w,k=x*v-y*u;
        return i*i+j*j+k*k<1e-18;
    }
}
