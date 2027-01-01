using UnityEngine;
using UnityEngine.Rendering;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using V=System.Numerics.Vector3;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Transparent, lit stains sit only on the flat wall and metal surfaces. The
    // game owns the concrete. Never write into its material or use a global decal.
    private readonly List<Renderer> marks=new();
    private Texture2D SoftMask(){
        const int size=128;
        var map=Own(new Texture2D(size,size,TextureFormat.RGBA32,true,false,false));
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            float dx=MathF.Abs((x+.5f)/64-1),dy=MathF.Abs((y+.5f)/64-1);
            float r=MathF.Pow(dx*dx*dx*dx+dy*dy*dy*dy,.25f);
            float t=Math.Clamp((1-r)*1.6f,0,1);
            pixels[x+y*size]=new(){r=0,g=0,b=0,a=(byte)(255*t*t*(3-2*t))};
        }
        map.wrapMode=TextureWrapMode.Clamp;map.filterMode=FilterMode.Trilinear;
        map.SetPixels32((Il2CppStructArray<Color32>)pixels,0);map.Apply(true,true);
        return map;
    }
    private void Weathering(){
        Shader fade=Shader.Find("Legacy Shaders/Transparent/Diffuse");
        if(fade==null || !fade.isSupported)fade=Shader.Find("Legacy Shaders/Transparent/VertexLit");
        if(fade==null || !fade.isSupported || usedLegacy){
            Info("No lit transparent shader or incomplete surface set, skipped overlays.");return;
        }
        var shadow=SoftMask();
        var groups=new Dictionary<(string Name,bool Door),HardwareBatch>();
        void Place(string id,float x,float y,float z,float w,float h,bool mirror=false,bool slide=false,bool flat=false,bool reverse=false){
            // Stop stains before the open east end of the new backing.
            if(Layout.Annex && !flat && !slide && z>=16.23f && x+w*.5f>12.44f){
                float left=x-w*.5f;
                if(left>=12.44f)return;
                w=12.44f-left;x=left+w*.5f;
            }
            // Do not bridge the open hydroponics bulkhead with old stains.
            if(!flat&&!slide&&z>=16.23f && x-w*.5f<7.94f && x+w*.5f>6.66f){
                float left=x-w*.5f,endX=x+w*.5f;
                if(left<6.66f)endX=6.66f;else if(endX>7.94f)left=7.94f;else return;
                x=(left+endX)*.5f;w=endX-left;
            }
            if(!groups.TryGetValue((id,slide),out var mesh))groups.Add((id,slide),mesh=new());
            int i=mesh.positions.Count;
            V up=flat?V.UnitZ:V.UnitY;
            V n=flat?V.UnitY:reverse?V.UnitZ:-V.UnitZ;
            V right=reverse?-V.UnitX:V.UnitX;
            void Point(float u,float v){
                V p=new V(x,y,z)+(u-.5f)*w*right+(v-.5f)*h*up;
                mesh.Put(p,n,mirror?-right:right,mirror?1:-1,mirror?1-u:u,v);
            }
            Point(0,0);Point(0,1);Point(1,1);Point(1,0);
            mesh.Quad(i,i+1,i+2,i+3);
        }
        // Rear face of the original corridor is Z=16.3571 m, floor Y=.0002 m.
        Place("seep",4.24f,1.755f,16.352f,2.22f,2.71f);
        Place("seep",9.95f,1.945f,16.352f,1.54f,2.33f,true);
        Place("seep",12.69f,1.67f,16.352f,1.414f,2.88f);
        Place("runoff",4.575f,.737f,16.345f,.615f,1.22f);
        Place("runoff",4.535f,2.135f,16.345f,.39f,.86f,true);
        Place("runoff",9.81f,1.869f,16.345f,.38f,1.41f);
        Place("runoff",2.99f,1.39f,16.345f,.54f,.877f,true);
        Place("runoff",4.592f,1.17f,16.015f,.265f,.248f,true);
        Place("bleed",5.227f,1.925f,16.346f,.496f,1.214f,true);
        Place("bleed",8.013f,1.725f,16.346f,.41f,1.612f);
        Place("bleed",9.351f,2.099f,16.346f,.502f,1.06f,true);
        Place("old seep",5.943f,2.021f,16.351f,1.68f,2.179f,true);
        Place("old seep",8.818f,1.76f,16.351f,1.374f,2.682f);
        foreach(var (x,width,h) in new[]{(2.88f,2.61f,.86f),(4.95f,2.31f,1.16f),(6.44f,1.34f,.737f),(9.39f,3.49f,.86f),(12.15f,2.49f,1.17f)})
            Place("dampfoot",x,h*.5f,16.348f,width,h,x>7);
        foreach(float x in new[]{5.82f,8.78f}){
            if(bedsSkin==null && x<7){
                Place("patina",x-.225f,.858f,15.212f,.837f,.164f,true);
                Place("patina",x+.52f,.813f,15.212f,.318f,.074f);
            }else if(bedsSkin==null){
                Place("patina",x+.238f,.842f,15.212f,.673f,.132f);
                Place("patina",x-.501f,.809f,15.212f,.269f,.066f,true);
            }
            Place("wash",x,.004f,15.52f,2.184f,1.56f,flat:true);
            foreach(float sx in new[]{x-.682f,x+.682f}){
                foreach(float z in new[]{15.27f,15.986f})Place("contact",sx,.005f,z,.207f,.207f,flat:true);
                Place("wash",sx+.019f,1.02f,16.35f,.167f,2.31f);
            }
            Place("wash",x,.72f,16.35f,2.07f,1.29f);
        }
        Place("wash",4.59f,1.293f,16.35f,.99f,1.127f);
        Place("wash",2.87f,1.96f,16.35f,1.544f,1.078f);
        Place("wash",4.592f,.004f,16.135f,.493f,.416f,flat:true);
        Place("contact",4.592f,.005f,16.211f,.282f,.267f,flat:true);
        Place("wash",7.3f,.004f,14.021f,2.87f,1.99f,flat:true);
        if(!Layout.Annex && doorsSkin==null)Place("patina",7.474f,.112f,16.30f,.861f,.206f);
        if(!Layout.Annex && doorsSkin==null)Place("patina",6.93f,1.151f,16.30f,.513f,.107f,true);
        if(pressureSkin==null)Place("patina",4.592f,1.067f,16.024f,.532f,.083f,true);
        if(!Layout.Annex && doorsSkin==null)foreach(int side in new[]{-1,1}){
            Place("patina",.11f,.127f,side*.038f,.98f,.22f,side>0,true,false,side>0);
            Place("patina",-.358f,1.16f,side*.038f,.522f,.108f,side<0,true,false,side>0);
        }
        foreach(var (key,group) in groups){
            bool black=key.Name is "contact" or "wash";
            float opacity=key.Name switch{
                "contact"=>.48f,"wash"=>.31f,"seep"=>.735f,"dampfoot"=>.73f,"runoff"=>.77f,
                "bleed"=>.38f,"old seep"=>.38f,_=>.74f};
            Texture2D tex;
            try{tex=black?shadow:Albedo(key.Name switch{"bleed"=>"runoff","old seep"=>"seep",_=>key.Name});}
            catch(Exception ex) when(ex is IOException or InvalidDataException){
                Plugin.Journal.LogWarning("Skipped decal "+key.Name);continue;
            }
            var mat=Own(new Material(fade){name="GH "+key.Name});
            mat.mainTexture=tex;
            mat.SetColor("_Color",key.Name=="patina"?new Color(.73f,.77f,.75f,opacity):new Color(1,1,1,opacity));
            mat.renderQueue=black?3004:key.Name=="runoff"?3003:3001;
            var go=new GameObject(mat.name);
            go.transform.SetParent(key.Door?door:root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=group.Mesh(this,mat.name);
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
            marks.Add(renderer);
        }
        Info($"Weathering {fade.name}, groups={marks.Count}, textures={textures.Count}");
    }
}
