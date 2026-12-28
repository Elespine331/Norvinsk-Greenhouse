using UnityEngine;

namespace GreenhouseLab;
internal sealed partial class Room {
    // Reuse the vein, normal and specular atlas. Vary bulb skins and waxy
    // foliage per species, not per plant. All instances share a single draw.
    readonly Dictionary<int,Material> tuberSkins=new();
    private Material Bulb(int crop){
        if(!tuberSkins.TryGetValue(crop,out var skin)){
            skin=Own(new Material(produceSkin));
            skin.name="GH soil crop "+crop;
            Color tint=crop switch{
                1=>new Color(.72f,.124f,.275f),
                4=>new Color(1.74f,.6f,.066f),
                5=>new Color(1.04f,.87f,.48f),
                _=>new Color(.73f,.88f,1.19f)
            };
            if(skin.HasProperty("_Color"))skin.SetColor("_Color",tint);
            if(skin.HasProperty("_BaseColor"))skin.SetColor("_BaseColor",tint);
            tuberSkins.Add(crop,skin);
        }
        return skin;
    }
}
