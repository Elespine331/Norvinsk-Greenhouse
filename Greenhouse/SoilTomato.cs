using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    private Material cherrySkin;
    private void CherryMaterial(byte[] pixels){
        if(cherrySkin==null){
            var map=Own(new Texture2D(256,256,TextureFormat.RGBA32,true,false,false));
            map.name="GH cherry skins";map.filterMode=FilterMode.Trilinear;
            map.wrapMode=TextureWrapMode.Clamp;map.anisoLevel=4;
            map.SetPixels32(PlantArray<Color32>(pixels),0);map.Apply(true,true);
            cherrySkin=Finish("tomato",Color.white);
            cherrySkin.mainTexture=map;
            if(cherrySkin.HasProperty("_Glossiness"))cherrySkin.SetFloat("_Glossiness",.345f);
        }
    }
}
