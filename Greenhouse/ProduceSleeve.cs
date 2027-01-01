using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using static System.MathF;

namespace GreenhouseLab;

// One opaque, unprinted kraft sleeve for first-person produce. Local +Y points out of
// the 86 x 50 mm opening. Root at the lip. All construction dimensions below are mm.
internal static class ProduceSleeve {
    private readonly record struct Row(float Y, float X, float Z, float Tuck);
    // Pinched and glued foot, hand pressure, shoulders and the turned-down mouth.
    private static readonly Row[] Profile = [
        new(-177,54.5f,1.15f,0), new(-176,56.2f,1.8f,0),
        new(-174.6f,56.9f,1.95f,0), new(-170,57.2f,1.9f,0),
        new(-169.2f,57.4f,2.3f,0), new(-168.5f,57.5f,1.6f,0),
        new(-166,57.7f,2.9f,.15f), new(-161,57.8f,5.7f,.8f),
        new(-152,58.0f,11.8f,2.5f), new(-138,58.4f,16.7f,5.6f),
        new(-124,59.8f,18.8f,6.2f), new(-114,61.2f,17.9f,7.5f),
        new(-106,62.9f,16.3f,8.2f), new(-99,63.6f,15.6f,8.7f),
        new(-92,62.7f,17.1f,7.9f), new(-84,61.8f,18.2f,7.4f),
        new(-76,60.4f,20.9f,6.7f), new(-65,58.6f,22.6f,6.1f),
        new(-52,55.6f,24.7f,5.1f), new(-39,51.5f,26.1f,3.8f),
        new(-25,46.4f,26.6f,2.8f), new(-16,44.7f,26.2f,2.2f),
        new(-10.3f,44.0f,25.9f,2), new(-9.4f,43.9f,25.7f,1.9f),
        new(-9.15f,44.9f,26.7f,1.8f), new(-8.1f,45.1f,26.95f,1.7f),
        new(-2.2f,44.8f,26.8f,1.55f), new(-.65f,44.52f,26.52f,1.4f),
        new(0,43.86f,25.92f,1.34f), new(-.18f,43.35f,25.4f,1.34f),
        new(-1.2f,43.15f,25.15f,1.36f), new(-7.7f,43.25f,25.16f,1.65f)
    ];

    // Quarter outline: re-entrant side fold, two pleats, rolled arris, broad face.
    private static readonly (float x,float z,float fold)[] Outline = [
        (1,0,1), (1,.074f,.87f), (1,.28f,.56f), (.998f,.52f,.235f),
        (.993f,.694f,.02f), (.969f,.861f,0), (.916f,.952f,0),
        (.814f,.994f,0), (.615f,1,0), (.378f,1,0), (.162f,1,0), (0,1,0)
    ];

    private static float Saturate(float t) => Math.Clamp(t,0f,1f);
    private static float Ridge(float t) => Max(0, 1-Abs(t));

    private static Vector3 Point(Row row, int i, bool lap = true) {
        int side = Outline.Length - 1, quadrant = i / side, offset = i % side;
        var (x,z,fold) = Outline[(quadrant & 1) == 0 ? offset : side - offset];
        if (quadrant is 1 or 2) x = -x;
        if (quadrant >= 2) z = -z;
        float y = row.Y;
        float a = i * Tau / (side * 4);
        float grip = Ridge((y+99)/58), foot = Ridge((y+150)/19);
        float shoulder = Ridge((y+55)/41), lip = Saturate((y+42)/33);
        float tension = grip + .47f*shoulder;
        float shape = Saturate((y+169)/22);
        float sideIn = row.Tuck * fold;
        // Thumb compression fans outward towards the shoulders. The bottom
        // diagonal is the gusset opening up beyond the sealed, flattened strip.
        float crease = -2.4f * Ridge((y+99-22*x-4*z)/9)
                     + 1.3f * Ridge((y+91-21*x-4*z)/7)
                     - 1.5f * Ridge((y+107+17*x-3*z)/8)
                     - 1.9f * Ridge((y+65+24*x+8*z)/10);
        float pressed = Ridge((y+140+27*Abs(x))/7);
        float crumple = tension * (.72f*Sin(7*a+.066f*y) + .39f*Sin(13*a-.043f*y));
        float xx = x*(row.X-sideIn + crumple + .32f*crease*grip);
        float zz = z*(row.Z+crumple*.65f+crease*tension-1.6f*pressed*foot);
        // Raised pasted overlap on the camera-facing -X gusset.
        if (lap && quadrant == 2 && offset is 2 or 3) xx -= (offset==2 ? 1.22f : .48f) * shape;
        xx += grip*1.7f - shoulder*.58f + lip*.29f*Sin(5*a+.55f);
        zz += grip*1.4f + .22f*shape*Sin(3*a+.4f) + lip*.18f*Cos(6*a);
        y += lip*(1.25f*x-.8f*z+.63f*Sin(4*a)+.48f*Sin(9*a+.2f)+.29f*Cos(14*a));
        y += grip*(1.45f*x+1.4f*Sin(2*a+.2f)) + foot*1.3f*x;
        return new Vector3(xx*.001f, y*.001f, zz*.001f);
    }

    private static Vector3 Edge(Row row, int i) {
        // Two close edges define the sharp lip of the glued side seam.
        if (i != 24) return Point(row, i > 24 ? i-1 : i);
        var a=Point(row,23); var b=Point(row,24,false);
        return new Vector3(a.x*.19f+b.x*.81f, a.y*.19f+b.y*.81f, a.z*.19f+b.z*.81f);
    }

    private static Mesh Paper() {
        int n = (Outline.Length-1)*4 + 1;
        var v = new List<Vector3>(2800);
        var uv = new List<Vector2>(2800);
        var faces = new List<int>(15000);
        // Length along the reference perimeter keeps paper fibre density even.
        var arc = new float[n+1];
        for (int i=1; i<=n; ++i) {
            var a = Edge(Profile[19], i-1); var b = Edge(Profile[19], i%n);
            arc[i] = arc[i-1]+Sqrt((a.x-b.x)*(a.x-b.x)+(a.z-b.z)*(a.z-b.z));
        }
        void Tri(int a,int b,int c) { faces.Add(a); faces.Add(b); faces.Add(c); }
        int previous = -1;
        void Loop(Row r, float t, bool split = false, bool inner = false) {
            int at = v.Count;
            for (int i=0; i<=n; ++i) {
                v.Add(Edge(r, i%n));
                uv.Add(new Vector2(.012f+.976f*arc[i]/arc[n], t/256f));
                if (i==0 || previous<0 || split) continue;
                int a = previous+i-1, b = at+i-1;
                if (inner) { Tri(a,b,a+1); Tri(a+1,b,b+1); }
                else { Tri(a,b,b+1); Tri(a,b+1,a+1); }
            }
            previous = at;
        }
        void Floor(float y) {
            int center = v.Count;
            v.Add(new Vector3(0,y*.001f,0));
            uv.Add(new Vector2(.5f,2f/256f));
            for (int i=0; i<n; ++i) {
                int a = previous+i;
                Tri(center,a,a+1);
            }
        }
        Loop(Profile[0],5);
        Floor(-176.95f);
        for (int j=1; j<=23; ++j) Loop(Profile[j],5+.875f*(Profile[j].Y+177));
        // Distinct atlas strips for the shadow under the cuff and paper roll.
        Loop(Profile[23],222,true);
        for (int j=24; j<Profile.Length; ++j) Loop(Profile[j],223+(j-24)*4);
        Loop(Profile[^1],211,true);
        for (int j=22; j>=20; --j) {
            var r = Profile[j];
            Loop(new Row(r.Y,r.X-.78f,r.Z-.72f,r.Tuck),211-.91f*(-r.Y-7.7f),inner:true);
        }
        // The top fruit rests in folded paper over the remaining contents.
        // A shallow V and a turned edge catch it instead of leaving a hollow shaft.
        int edge=previous;
        int Liner(float x, float z, float y) {
            int ix=v.Count;
            v.Add(new Vector3(x,y,z));
            uv.Add(new Vector2(.5f+x*9f,(177+z*475)/256f));
            return ix;
        }
        float Seat(float x,float z) {
            float height = -22.05f + .123f*Math.Clamp(x, -21, 20) + .082f*Abs(z)
                         + 2.15f*Ridge((x+.44f*z)/6) - 1.05f*Ridge((z-8-.14f*x)/5);
            return height*.001f;
        }
        foreach (float scale in new float[]{1f,.939f,.846f,.69f,.48f,.31f,.17f}) {
            int next=v.Count;
            for (int i=0; i<=n; ++i) {
                var e=v[edge+i];
                float x=e.x*scale, z=e.z*scale;
                float y=scale==1f ? e.y : scale>.9f ? e.y-.0033f : Seat(1000*x,1000*z);
                int a=previous+i, b=Liner(x,z,y);
                if (scale==1f || i==0) continue;
                Tri(a-1,b-1,b); Tri(a-1,b,a);
            }
            previous=next;
        }
        int hub=Liner(0,0,Seat(0,0));
        for(int i=0;i<n;++i) Tri(hub,previous+i+1,previous+i);
        var mesh = new Mesh { name="GH produce sleeve" };
        try {
            // Fit the centre of the pouch to the native IFR palm. Leave the
            // folded foot and the collar unscaled so the liner and fruit still seat.
            for(int j=0;j<v.Count;j++){
                var b=v[j];
                float y=b.y*1000f;
                float g=Min(Mathf.Clamp01((-y-10f)/42f),Mathf.Clamp01((y+177f)/21f));
                float grip=Mathf.Clamp01(1f-Abs(y+97f)/43f);
                b.x*=1f+.14f*g;
                b.z=b.z*(1f+(.4f+.4f*grip)*g)-.002f*g;
                v[j]=b;
            }
            mesh.vertices=RenderBudget.Native(v); mesh.uv=RenderBudget.Native(uv);
            mesh.SetTriangles(RenderBudget.Native(faces),0,true);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        } catch { UnityEngine.Object.Destroy(mesh); throw; }
    }

    private static Texture2D Kraft() {
        var data=new Il2CppStructArray<Color32>(256*256);
        var pixels=data.AsSpan();
        uint state=413617;
        static byte B(float v)=>(byte)Math.Clamp((int)v,0,255);
        Span<float> score = stackalloc float[256];
        for (int x=0; x<256; ++x) {
            float d=Abs(x-128);
            score[x]=-15*Ridge(d/4)+6*Ridge((d-5)/2)-18*Ridge((x-134)/1.9f)
                    +9*Ridge((x-137)/2)-4*Ridge((d-19)/3)+1.45f*Sin(x*.54f);
        }
        for (int y=0; y<256; ++y) {
            float outside= y<159 ? 1 : 0;
            float light = y<159 ? -13*Ridge((y-12)/2f)-11*Ridge((y-151)/3f)+4*Ridge((y-10)/2f)
                        : y<217 ? -85+64*Saturate((y-181)/31f)
                        : -27*Ridge((y-222)/5f)+10*Ridge((y-238)/8f)-12*Ridge((y-251)/9f);
            for (int x=0; x<256; ++x) {
                state=unchecked(state*1664525u+1013904223u);
                float grain=(((state>>24)&255)-127f)*.044f+(((state>>12)&255)-127f)*.026f;
                float fleck=(state&255)<2 ? -11 : 0;
                float shade=grain+fleck+light+score[x]*(.45f+.55f*outside);
                pixels[y*256+x]=new Color32(B(184+shade),B(146+shade*.91f),B(100+shade*.79f),255);
            }
        }
        var texture=new Texture2D(256,256,TextureFormat.RGBA32,true,false,false) { name="GH unbleached paper" };
        try {
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=FilterMode.Bilinear;
            texture.SetPixels32(data,0); texture.Apply(true,true);
            return texture;
        } catch { UnityEngine.Object.Destroy(texture); throw; }
    }

    internal static (Mesh mesh, Material skin, Texture2D atlas) Build() {
        var shader=Shader.Find("Standard");
        if (shader == null) throw new InvalidOperationException("Produce sleeve requires Standard");
        Mesh mesh=null; Material skin=null; Texture2D atlas=null;
        try {
            mesh=Paper(); atlas=Kraft();
            skin=new Material(shader) { name="GH kraft sleeve", mainTexture=atlas };
            skin.SetFloat("_Metallic",0);
            skin.SetFloat("_Glossiness",.13f);
            skin.SetFloat("_GlossyReflections",0);
            skin.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            skin.SetVector("_Color",new Vector4(.85f,.85f,.85f,1));
            return (mesh,skin,atlas);
        } catch {
            if (skin!=null) UnityEngine.Object.Destroy(skin);
            if (atlas!=null) UnityEngine.Object.Destroy(atlas);
            if (mesh!=null) UnityEngine.Object.Destroy(mesh);
            throw;
        }
    }
}
