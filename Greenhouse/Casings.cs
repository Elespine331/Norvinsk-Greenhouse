using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Per-installation charts. Pixel extents, margins and axes match Foundry/Jackets.py.
    private Material pressureSkin,driveSkin,bedsSkin,hoodSkin,linerSkin,doorsSkin;
    private readonly record struct Sheet(Material Mat,int X,int Y,int W,int H) {
        public float U(float u)=>(X+10+(W-20)*u)/2048f;
        public float Vt(float v)=>(Y+10+(H-20)*v)/1024f;
        public bool Valid=>Mat!=null;
    }
    private Sheet Chart(string id,int x,int y,int w,int h){
        if(usedLegacy)return default;
        Material mat=id switch {
            "pressure"=>Master(ref pressureSkin,id),
            "drive"=>Master(ref driveSkin,id),
            "beds"=>Master(ref bedsSkin,id),
            "hood"=>Master(ref hoodSkin,id),
            "liner"=>Master(ref linerSkin,id),
            "doors"=>Master(ref doorsSkin,id),
            _=>throw new ArgumentOutOfRangeException(nameof(id))};
        return ReferenceEquals(mat,metal)?default:new(mat,x,y,w,h);
    }
    // Local planar faces retain the original rolled edges, LOD and colliders.
    private Sheet CaseFace(Part p,V normal){
        bool front=normal.Z<-.999f,top=normal.Y>.999f;
        switch(p.Name){
            case "water junction":
                if(front)return Chart("pressure",0,0,704,848);
                if(top)return Chart("pressure",0,848,704,176);
                if(MathF.Abs(normal.X)>.999f)return Chart("pressure",normal.X<0?704:1040,0,336,848);
                break;
            case "valve access" when front:return Chart("pressure",1376,0,496,496);
            case "extractor case" when front:return Chart("pressure",1376,496,672,528);
            case "clean bench deck" when top:return Chart("hood",0,0,2048,640);
            case "stainless liner" when front:return Chart("liner",0,0,1024,512);
            case "washback" when front:return Chart("liner",p.Center.x<7?0:752,512,752,512);
            case "panel" when front:return Chart("doors",0,0,656,1024);
            case "panel" when normal.Z>.999f:return Chart("doors",656,0,656,1024);
            case "future extension inset" when front:return Chart("doors",1312,0,736,1024);
            case "skid" when top:return Chart("pressure",704,848,672,176);
        }
        return default;
    }
    private Sheet FoldedCase(float x,float z,float hx,float hz,float y){
        // Dimensions are standard stock sizes in metres from FormedBed and CleanBench.
        if(hx==.574f && hz==.3295f)return Chart("beds",0,x<7?0:512,2048,336);
        if(hx==.710f && hz==.3855f)return Chart("beds",0,x<7?336:848,2048,176);
        if(hx==1.083f && hz==.362f)return Chart("hood",0,640,2048,272);
        if(hx==.714f && hz==.390f)return Chart("hood",x<7?0:1024,912,1024,112);
        if(hx==.196f && z==16.246f)return Chart("drive",1536,600,512,424);
        if(hx==.237f && z==15.663f){
            int i=x<11?(y<.2f?0:y<.5f?1:2):(y<.2f?3:4);
            return i switch {
                0=>Chart("liner",1024,0,512,256),
                1=>Chart("liner",1024,256,512,128),
                2=>Chart("liner",1024,384,512,128),
                3=>Chart("liner",1536,0,512,384),
                _=>Chart("liner",1536,384,512,128)};
        }
        if(hx==.110f && z==15.88f)return Chart("liner",1504,x<7?512:768,544,256);
        return default;
    }
    private Sheet MotorCase(V p,V axis,float first){
        if(axis==V.UnitX && first==2.188f)return Chart("drive",1536,0,512,600);
        if(axis==V.UnitY && p.X>=3.31f && p.X<3.85f){
            int index=(int)MathF.Round((p.X-3.312f)/.264f);
            if(first==.762f)return Chart("drive",index*512,0,512,800);
            if(first==1.326f)return Chart("drive",index*512,800,512,224);
        }
        return default;
    }
}
