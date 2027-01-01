using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    private Material feed, drain, rust, slab;
    private bool mapped, usedLegacy;
    // Only keep references to the scene's own materials. They remain owned by the
    // game and are never modified, written to the cache or released by Room.
    private void BindExistingFinishes(){
        Material Native(int slot,string name,Material fallback){
            if(Layout.Annex)return fallback;
            try{
                var list=Find(shell,"Basement_Room_LOD0").GetComponent<MeshRenderer>().sharedMaterials;
                if(slot<list.Length && list[slot]!=null && list[slot].name.StartsWith(name,StringComparison.OrdinalIgnoreCase)
                   && list[slot].shader!=null && list[slot].shader.isSupported)return list[slot];
            }catch(Exception e){Info($"Native {name} unavailable: {e.Message}");}
            return fallback;
        }
        slab=Native(0,"City_Concrete_slab_rough",concrete);
        feed=Native(7,"City_OldPipe_Green",paint);
        drain=Native(8,"City_OldPipe_Gray",pipe);
        Info($"Finishes slab={slab.name} feed={feed.name} return={drain.name} normal={mapped} glossMaps={textures.Keys.Count(k=>k.EndsWith("_m",StringComparison.Ordinal))} fallback={usedLegacy}");
    }
    private void Surface(Material mat,string id){
        void Coat(string tile,Color tint,float metalness,float scale=1f,float strength=1f){
            try{
                var baseMap=Albedo(tile+"_d");
                var normalMap=Albedo(tile+"_n");
                mat.mainTexture=baseMap;
                if(mat.HasProperty("_Color"))mat.SetColor("_Color",tint);
                if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",tint);
                if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",metalness);
                if(mat.HasProperty("_BumpMap")){
                    mat.SetTexture("_BumpMap",normalMap);
                    mat.EnableKeyword("_NORMALMAP");
                    if(mat.HasProperty("_BumpScale"))mat.SetFloat("_BumpScale",strength);
                    mapped=true;
                }
                // Build 48982 ships two stripped versions of Standard. The
                // bunker variant includes normal + metal/gloss only alongside
                // emission. Its emission is explicitly zero, including at night.
                float smooth=tile switch{"steel"=>.38f,"paint"=>.32f,"concrete"=>.169f,"rubber"=>.213f,_=>.25f};
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",smooth*scale);
                if(mat.HasProperty("_Temperature") && mat.HasProperty("_MetallicGlossMap") &&
                   id is "service green" or "galvanized" or "reinforcement" or "pipe" or "polymer" or "growing medium" or "brushed inox"){
                    mat.SetTexture("_MetallicGlossMap",Albedo(tile+"_m"));
                    mat.SetColor("_EmissionColor",Color.black);
                    mat.EnableKeyword("_EMISSION");
                    mat.EnableKeyword("_METALLICGLOSSMAP");
                    mat.SetFloat("_GlossMapScale",scale);
                }
            }catch(Exception e) when (e is IOException or InvalidDataException){
                // An interrupted texture upgrade should not seal the corridor.
                if(!usedLegacy)Plugin.Journal.LogWarning("Using legacy surface cache: "+e.Message);
                usedLegacy=true;
                mat.mainTexture=Albedo(tile=="earth"?"earth":tile=="rubber"?"rubber":"workshop");
            }
        }
        switch(id){
            case "brushed inox": Coat("inox",Color.white,.52f,1,.86f);break;
            case "service green": Coat("paint",new(1.04f,1.07f,1f),.10f);break;
            case "reinforcement": Coat("paint",new(.68f,.69f,.66f),.17f,.85f);break;
            case "galvanized": Coat("steel",new(.92f,.99f,.97f),.32f);break;
            case "pipe": Coat("steel",new(1.20f,1.21f,1.16f),.48f,1.04f);break;
            case "gasket": Coat("polymer",new(.215f,.239f,.265f),.02f,.8f,.65f);break;
            case "worn ochre": Coat("steel",new(1.75f,1.14f,.38f),.08f,.74f);break;
            case "valve": Coat("steel",new(1.53f,.31f,.16f),.10f,.9f);break;
            case "corrosion": Coat("steel",new(.89f,.43f,.235f),.04f,.46f,1.36f);break;
            case "polymer": Coat("polymer",Color.white,0);break;
            case "anti-slip": Coat("rubber",new(1.14f,1.12f,1.10f),0,1,1f);break;
            case "growing medium": Coat("earth",new(.84f,.76f,.78f),0,.89f,.83f);break;
            case "lining": Coat("concrete",Color.white,0);break;
            // Indicator covers and signs keep their own colour and unique UVs.
        }
    }
}
