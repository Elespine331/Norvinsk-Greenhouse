using UnityEngine;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;
internal sealed partial class Room {
    private Material pressure;
    private void PressureFace(Vector3 center,float radius){
        if(pressure==null){
            var m=Finish("dial",Color.white);
            m.mainTexture=Albedo("dial");
            pressure=m;
        }
        RoundFace(Batch(pressure),Vec(center),radius,.5f,.5f,.5f);
    }
    private void Gauge(Vector3 center,float radius){
        RoundFace(Batch(Master(ref decals,"engraved")),Vec(center),radius,180/1024f,344/1024f,164/1024f);
    }
    private static void RoundFace(HardwareBatch face,V p,float radius,float u,float v,float extent){
        int k=face.positions.Count;
        face.Put(p,-V.UnitZ,V.UnitX,-1,u,v);
        for(int i=0;i<64;i++){
            float a=i*MathF.Tau/64, x=MathF.Sin(a),y=MathF.Cos(a);
            face.Put(p+new V(radius*x,radius*y,0),-V.UnitZ,V.UnitX,-1,u+extent*x,v+extent*y);
            face.Triangle(k,k+1+i,k+1+(i+1)%64);
        }
    }
    // Pixel rectangles are measured from the top left of Plates.py. A positive
    // radius winds the label around the front of a vertical cartridge.
    private void Stamp(string id,Vector3 center,float width,float height,float radius=0){
        var (left,top,w,h)=id switch {
            "starterDoor"=>(12,12,462,470),"relayDoor"=>(492,12,252,354),
            "isolator"=>(764,12,248,248),"starter"=>(364,506,480,160),
            "motor"=>(364,686,480,160),"filter1"=>(246,870,240,136),
            "filter2"=>(508,870,240,136),"filter3"=>(770,870,240,136),
            "warning"=>(764,282,248,107),"hazard"=>(862,510,148,148),
            "scope"=>(493,388,252,89),"lab"=>(12,872,212,130),
            "flow"=>(768,408,240,72),
            _=>throw new ArgumentException(id)
        };
        var b=Batch(Master(ref decals,"engraved"));
        V c=Vec(center);
        int count=radius>0?24:1;
        for(int i=0;i<=count;i++){
            int k=b.positions.Count;
            float f=(float)i/count,dx=(f-.5f)*width,a=radius>0?dx/radius:0;
            V n=new(MathF.Sin(a),0,-MathF.Cos(a)),t=new(MathF.Cos(a),0,MathF.Sin(a));
            V p=c+(radius>0?n*radius:t*dx);
            float u=(left+w*f)/1024;
            b.Put(p-height*.5f*V.UnitY,n,t,-1,u,1-(top+h)/1024f);
            b.Put(p+height*.5f*V.UnitY,n,t,-1,u,1-top/1024f);
            if(i>0)b.Quad(k-2,k-1,k+1,k);
        }
    }
}