using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace GreenhouseLab;

internal sealed partial class Room {
    // Crop cards in species order, one blank, then the four soil plot numbers.
    private const int BlankCard=FarmSpecies.Count,FirstPlotCard=BlankCard+1;
    readonly MeshRenderer[] tags=new MeshRenderer[FarmSpecies.Slots];
    readonly Material[] handwriting=new Material[FirstPlotCard+PlantOptions.SoilSlots];
    private void FieldCards(){
        using var files=new BinaryReader(typeof(Room).Assembly.GetManifestResourceStream("Greenhouse.SeedLabels"));
        int w=files.ReadInt32(),h=files.ReadInt32(),n=files.ReadInt32();
        if(w!=384||h!=124||n!=handwriting.Length)throw new InvalidDataException("Field cards");
        var pixels=new Il2CppStructArray<Color32>(w*h);
        for(int i=0;i<n;i++){
            var tex=Own(new Texture2D(w,h,TextureFormat.RGBA32,true,false,false));
            files.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan()));
            tex.name="GH seed card "+i;
            tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Trilinear;
            tex.anisoLevel=4;tex.mipMapBias=-.39f;tex.SetPixels32(pixels,0);tex.Apply(true,true);
            var id="ghfield"+i;
            var m=Finish(id,new Color(.89f,.88f,.84f));
            m.mainTexture=tex;
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.076f);
            handwriting[i]=m;stencils[id]=m;
        }
    }
    private void FitPartitions(float x){
        if(handwriting[0]==null)FieldCards();
        // Removable folded divider, relieved at both irrigation lines.
        Box("tray partition",new(x,.940f,15.60f),new(.011f,.055f,.69f),trim);
        foreach((float a,float b) in new[]{(15.256f,15.389f),(15.447f,15.746f),(15.804f,15.94f)}){
            Box("fold",new(x,.983f,(a+b)*.5f),new(.011f,.034f,b-a),trim);
            Box("hem",new(x,.999f,(a+b)*.5f),new(.019f,.005f,b-a),metal);
        }
        for(int j=0;j<2;j++){
            int i=(x<7?0:2)+j;
            float u=x+(j==0?-.408f:.408f);
            Box("card pocket",new(u,.871f,15.207f),new(.315f,.08f,.018f),trim);
            Box("card lip",new(u,.837f,15.196f),new(.299f,.006f,.007f),metal);
            Label("ghfield"+(FirstPlotCard+i),new(u-.089f,.872f,15.196f),.084f,.043f);
            tags[i]=Label("ghfield"+BlankCard,new(u+.044f,.872f,15.196f),.17f,.054f);
            foreach(int side in new[]{-1,1}) Fix(new(u+side*.144f,.875f,15.197f),Vector3.back,.0048f,2);
        }
    }
}
