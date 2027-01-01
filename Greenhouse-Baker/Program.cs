using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using GreenhouseLab;
using GreenhouseBaker;

if(args.Length is <1 or >2)throw new ArgumentException("Baker <new output folder> [override folder]");
var root=Path.GetFullPath(args[0]);
if(Directory.Exists(root))throw new IOException("Use a fresh bake directory");
Directory.CreateDirectory(root);
var (pigment,normal,finish)=Plot.GardenMaps();
void Map(string name,int side,uint[] pixels){
    if(pixels.Length!=side*side)throw new InvalidDataException(name);
    using var writer=new BinaryWriter(File.Create(Path.Combine(root,name+".rgba")));
    writer.Write(side);writer.Write(side);writer.Write(MemoryMarshal.AsBytes(pixels.AsSpan()));
}
Map("foliage",512,pigment);Map("relief",512,normal);
Map("cuticle",512,finish);Map("cherries",256,Plot.CherryMap());

var done=new HashSet<CropFile>();
int overrides=0;
foreach(bool low in new[]{false,true})for(int crop=0;crop<FarmSpecies.Count;crop++){
    for(int slot=0;slot<FarmSpecies.Slots;slot++)
    if(FarmSpecies.Supports(crop,slot))
    for(int phase=1;phase<=(FarmSpecies.Repeats(crop)?8:5);phase++){
        var key=CropFile.Select(crop,slot,phase>6?phase-4:phase,phase>6,low);
        if(!done.Add(key))continue;
        string path=Path.Combine(root,key.Relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string custom=args.Length==2?Path.Combine(args[1],key.Relative):null;
        if(custom!=null&&File.Exists(custom)){
            File.Copy(custom,path);overrides++;
        }else{
            var plot=new Plot(low);
            plot.Grow(key.Layout,crop,phase);
            WriteGlb(path,key,plot);
        }
        // Run the client's exact buffer, attribute, material and index checks.
        try{key.Read(root);}
        catch(Exception e){throw new InvalidDataException(key.Relative,e);}
    }
}
if(done.Count!=378)throw new InvalidDataException("Unexpected plot count");
Console.WriteLine($"Baked and verified {done.Count} GLBs ({overrides} overrides) + 4 surface maps");

static void WriteGlb(string path,CropFile key,Plot plot){
    var accessors=new List<object>();var views=new List<object>();
    var primitives=new List<object>();var materials=new List<object>();
    using var binary=new MemoryStream();
    int Channel<T>(List<T> list,string type,float[] min=null,float[] max=null) where T:unmanaged {
        bool index=typeof(T)==typeof(int);
        var span=MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(list));
        int id=views.Count;
        views.Add(new{ buffer=0,byteOffset=binary.Position,byteLength=span.Length,target=index?34963:34962 });
        accessors.Add(new{ bufferView=id,componentType=index?5125:5126,count=list.Count,type,min,max });
        binary.Write(span);
        return id;
    }
    Vector3 origin=CropFile.Origin(key.Layout);
    foreach(var (surface,g) in plot.groups){
        if(g.indices.Count==0)throw new InvalidDataException("Empty surface");
        // The same packed streams serve as glTF local coordinates and Unity
        // mesh data. The scene supplies the plot's origin and the shader maps.
        Vector3 lo=new(float.PositiveInfinity),hi=new(float.NegativeInfinity);
        for(int i=0;i<g.positions.Count;i++){
            var p=g.positions[i]-origin;
            g.positions[i]=p;
            lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);
        }
        int position=Channel(g.positions,"VEC3",[lo.X,lo.Y,lo.Z],[hi.X,hi.Y,hi.Z]);
        var attrs=new{ POSITION=position,NORMAL=Channel(g.normals,"VEC3"),TANGENT=Channel(g.tangents,"VEC4"),TEXCOORD_0=Channel(g.uv,"VEC2") };
        primitives.Add(new{ attributes=attrs,indices=Channel(g.indices,"SCALAR"),material=materials.Count,mode=4 });
        float[] color=surface switch{
            9=>[.63f,.078f,.022f,1],1=>[.23f,.012f,.042f,1],4=>[.86f,.21f,.02f,1],
            5=>[.6f,.36f,.105f,1],10=>[.84f,.74f,.57f,1],11=>[.66f,.026f,.089f,1],
            12=>[.88f,.045f,.012f,1],13=>[.76f,.016f,.032f,1],_=>[.095f,.28f,.04f,1]
        };
        materials.Add(new{ name=CropFile.MaterialName(surface),
            pbrMetallicRoughness=new{baseColorFactor=color,metallicFactor=0,roughnessFactor=.79f} });
    }
    var model=new{
        asset=new{version="2.0",generator="Norvinsk Greenhouse"},scene=0,scenes=new[]{new{nodes=new[]{0}}},
        nodes=new[]{new{name=key.Name,mesh=0}},meshes=new[]{new{name=key.Name,primitives}},
        materials,accessors,bufferViews=views,buffers=new[]{new{byteLength=binary.Length}}
    };
    var json=JsonSerializer.SerializeToUtf8Bytes(model,new JsonSerializerOptions{
        DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    });
    int padded=(json.Length+3)&~3;
    using var f=new BinaryWriter(new FileStream(path,FileMode.CreateNew));
    f.Write(0x46546c67);f.Write(2);f.Write(28+padded+(int)binary.Length);
    f.Write(padded);f.Write(0x4e4f534a);f.Write(json);
    for(int i=json.Length;i<padded;i++)f.Write((byte)32);
    f.Write((int)binary.Length);f.Write(0x004e4942);
    binary.WriteTo(f.BaseStream);
}
