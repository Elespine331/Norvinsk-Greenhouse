using System.Numerics;
namespace GreenhouseBaker;

// Keep the geometry in plot-sized batches. Splitting the leaves into
// individual GameObjects would multiply renderer count and draw calls.
internal sealed class Geometry {
    internal readonly List<Vector3> positions=new(), normals=new();
    internal readonly List<Vector4> tangents=new();
    internal readonly List<Vector2> uv=new();
    internal readonly List<int> indices=new();
    internal void Put(Vector3 p,Vector3 n,Vector3 t,float hand,float u,float v){
        positions.Add(p); normals.Add(n); tangents.Add(new(t,hand)); uv.Add(new(u,v));
    }
    internal void Quad(int a,int b,int c,int d){
        indices.Add(a); indices.Add(b); indices.Add(c);
        indices.Add(a); indices.Add(c); indices.Add(d);
    }
}

internal sealed partial class Plot(bool low) {
    private bool Low=>low;
    internal readonly Dictionary<int,Geometry> groups=new();
    private Geometry Batch(int id){
        if(!groups.TryGetValue(id,out var batch))groups[id]=batch=new();
        return batch;
    }
    internal void Grow(int slot,int crop,int stage){
        float g=stage switch{1=>.18f,2=>.38f,3=>.535f,4=>.8f,_=>1f};
        float set=stage switch{6=>0,7=>.535f,8=>.8f,_=>g};
        if(!FarmSpecies.Supports(crop,slot))throw new InvalidDataException("Crop does not fit this plot");
        if(!FarmSpecies.Hydro(slot)){
            float x=GreenhouseLab.CropFile.Origin(slot).X;
            if(crop==0){
                SoilTomato(x-.135f,.964f,15.36f,1+slot*3,g,set);
                SoilTomato(x+.126f,.964f,15.664f,2+slot*3,g,set);
            }else if(crop is 9 or 10)SoilRoots(x,slot,crop,g);
            else if(crop==11){
                SweetPepper(x-.14f,15.35f,571+slot*2,g,set);
                SweetPepper(x+.14f,15.567f,572+slot*2,g,set);
            }else SoilVegetables(x,slot,crop,g);
        }else if(crop is 7 or 12){
            for(int i=0;i<24;i++){
                int seed=100+i;
                float x=5.877f+(i%12<6?-.176f:.176f),y=i<12?.866f:1.491f,z=17.174f+.38f*(i%6);
                if(crop==12)HydroStrawberry(new(x,y,z),seed,g,set);
                else {
                    float size=stage==5?(seed%9==3?.72f:seed%5==0?.83f:1f):g;
                    HydroLettuce(x,y,z,seed,size);
                }
            }
        }else if(crop==8)for(int j=0;j<4;j++)
            HydroVine(8.729f,.798f,17.248f+.586f*j,47+j,j==3?MathF.Min(.77f,g):g,set);
        else throw new InvalidDataException("Missing hydroponic model");
    }
}
