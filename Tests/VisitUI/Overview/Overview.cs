using GreenhouseLab;

// dotnet run --project Tests/VisitUI/Overview -- <game root> ...
// Uses only the installed mesh, never writes geometry or extracts assets.
if(args.Length==0)throw new ArgumentException("Expected one or more EFT 48982 game directories");
foreach(string root in args){
    string data=Path.Combine(root,"EscapeFromTarkov_Data");
    var dry=Read(false);
    var wet=Read(true);
    if(!Read(false).SequenceEqual(dry))throw new Exception("Dry cap changed across builds");
    int closed=0,open=0,guard=0;
    for(int i=0;i<41;i++)for(int j=0;j<40;j++){
        var x=5.30+.1*i;var z=16.50+.1*j;
        if(dry.Any(t=>t.Covers(x,z)))closed++;
        if(!wet.Any(t=>t.Covers(x,z)))open++;
    }
    for(int i=0;i<130;i++)for(int j=0;j<95;j++){
        double x=1.037+i*.10,z=12.033+j*.10;
        if(x>=5.256 && x<=9.344 && z>=16.41 && z<=20.505)continue;
        if(dry.Any(t=>t.Covers(x,z))!=wet.Any(t=>t.Covers(x,z)))throw new Exception($"Changed outside wet bay at {x}/{z}");
        guard++;
    }
    double removed=dry.Sum(t=>t.Area)-wet.Sum(t=>t.Area);
    if(closed!=1640 || open!=1640 || Math.Abs(removed-4.088*4.095)>.001)
        throw new Exception($"Unexpected aperture {closed}/{open}/{removed}");
    Console.WriteLine($"PASS {Path.GetFileName(Path.GetDirectoryName(root))}: sealed {closed}, clear {open}, unchanged outside {guard}, delta {removed:F5} m2");
    List<Tri> Read(bool enable){
        using var r=new BinaryReader(WallOpenings.Build(data,"Hideout_Stub_LOD0",enable));
        if(r.ReadInt32()!=0x314d4847 || r.ReadInt32()!=426)throw new InvalidDataException();
        var points=new Pt[r.ReadInt32()];
        if(r.ReadInt32()!=7 || r.ReadInt32()!=1)throw new InvalidDataException();
        for(int i=0;i<points.Length;i++){
            double x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle();
            const double sine=-1.0000001343588565,cosine=-1.3435885648505064e-7;
            points[i]=new(x,cosine*y-sine*z,sine*y+cosine*z);
            for(int j=0;j<9;j++)if(!float.IsFinite(r.ReadSingle()))throw new InvalidDataException();
        }
        var result=new List<Tri>();
        int count=r.ReadInt32();
        for(int i=0;i<count;i+=3){
            var a=points[r.ReadInt32()];var b=points[r.ReadInt32()];var c=points[r.ReadInt32()];
            if(a.Plane && b.Plane && c.Plane)result.Add(new(a,b,c));
        }
        if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
        return result;
    }
}
readonly record struct Pt(double X,double Y,double Z){
    public bool Plane=>Math.Abs(Y-3.110612)<.001;
    public double Side(Pt b,double x,double z)=>(b.X-X)*(z-Z)-(b.Z-Z)*(x-X);
}
readonly record struct Tri(Pt A,Pt B,Pt C){
    public double Area=>Math.Abs(A.Side(B,C.X,C.Z))*.5;
    public bool Covers(double x,double z){
        if(Area<1e-10)return false;
        double a=A.Side(B,x,z),b=B.Side(C,x,z),c=C.Side(A,x,z);
        return Math.Min(a,Math.Min(b,c))>=-1e-9 || Math.Max(a,Math.Max(b,c))<=1e-9;
    }
}
