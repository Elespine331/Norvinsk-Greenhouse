using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    private Material produceSkin;
    private void LeafMaterial(byte[][] maps){
        if(produceSkin==null){
            var rgb=maps[0];var bump=maps[1];var smooth=maps[2];
            Texture2D Tile(byte[] pix,string name,bool linear){
                var t=Own(new Texture2D(512,512,TextureFormat.RGBA32,true,linear,false));
                t.name="GH produce "+name;t.filterMode=FilterMode.Trilinear;
                t.anisoLevel=4;t.mipMapBias=-.26f;t.wrapMode=TextureWrapMode.Clamp;
                t.SetPixels32(PlantArray<Color32>(pix),0);t.Apply(true,true);
                return t;
            }
            var m=Finish("produce",Color.white);
            m.mainTexture=Tile(rgb,"pigment",false);
            if(m.HasProperty("_BumpMap")){
                m.SetTexture("_BumpMap",Tile(bump,"relief",true));m.EnableKeyword("_NORMALMAP");
            }
            if(m.HasProperty("_MetallicGlossMap")){
                m.SetTexture("_MetallicGlossMap",Tile(smooth,"cuticle",true));m.EnableKeyword("_METALLICGLOSSMAP");
                if(m.HasProperty("_GlossMapScale"))m.SetFloat("_GlossMapScale",1f);
                if(m.HasProperty("_Temperature")&&m.HasProperty("_EmissionColor")){
                    m.SetColor("_EmissionColor",Color.black);m.EnableKeyword("_EMISSION");
                }
            }
            produceSkin=m;
        }
    }
}
