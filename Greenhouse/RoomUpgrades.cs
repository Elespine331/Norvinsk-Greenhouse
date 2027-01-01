using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Equipment groups are local to this room. Only the server snapshot unlocks them.
    private Transform equipmentParent;
    private Transform AssemblyRoot=>equipmentParent==null?root.transform:equipmentParent;
    private readonly GameObject[] equipment=new GameObject[3], signs=new GameObject[3];
    private int tier=0;
    private Light eastAisle;
    private void InstallPreviews(){
        GameObject Group(string name){
            var go=new GameObject(name);
            go.transform.SetParent(root.transform,false);
            go.SetActive(false);
            return go;
        }
        // One-time batches. The original hideout shell, both beds and the
        // moving door are never rebuilt during installation or upgrades.
        for(int i=0;i<3;i++){
            signs[i]=Group("GH rating plate "+(i+1));
            try{
                Label("stage"+(i+1),i==2?new Vector3(7.3f,2.337f,16.242f):new Vector3(7.3f,1.79f,16.295f),.431f,.096f,false,signs[i].transform);
            }catch(Exception ex) when(ex is IOException or InvalidDataException){Info("No rating plate "+ex.Message);}
        }
        for(int i=1;i<3;i++){
            var go=Group("GH equipment "+(i+1));
            equipmentParent=go.transform;
            int ne=emergency.Count,nl=lamps.Count,np=lights.Count,nm=marks.Count,nd=lods.Count;
            try{
                if(i==1){
                    Municipal();
                    SkidContacts();
                    foreach(float x in new[]{5.82f,8.78f})Regulator(x);
                }else{
                    CleanBench();
                    if(!nativeBenchBottles)ReagentMarks();
                    BenchContacts();
                    Label("cleanbench",new(11.085f,2.125f,15.60f),.52f,.13f);
                    var inox=Finish("brushed inox",Color.white);
                    foreach(float x in new[]{5.82f,8.78f})HygienePanel(x,inox);
                    BakeHardware();
                    HydroBay();
                }
                BakeHardware();
                equipment[i]=go;
            }catch(Exception ex){
                Plugin.Journal.LogWarning($"Equipment {i+1} skipped: {ex}");
                UnityEngine.Object.Destroy(go);
                emergency.RemoveRange(ne,emergency.Count-ne);
                lamps.RemoveRange(nl,lamps.Count-nl);
                lights.RemoveRange(np,lights.Count-np);
                marks.RemoveRange(nm,marks.Count-nm);
                lods.RemoveRange(nd,lods.Count-nd);
                parts.Clear();batches.Clear();fittings.Clear();
                break;
            }finally{equipmentParent=null;}
        }
    }

    // The physical transition can wait for an occupied bench or hydro floor.
    // Permission checks always use the current profile's tier, even while waiting.
    private void ShowEquipment(int level){
        if(level==3)equipment[2].SetActive(true);
        closure.SetActive(level!=3);
        setWetCutaway?.Invoke(level==3);
        if(eastAisle!=null)eastAisle.transform.localPosition=
            level==3?new(11.21f,2.47f,14.14f):new(11.21f,2.39f,14.515f);
        for(int i=0;i<3;i++){
            signs[i].SetActive(i+1==level);
            if(equipment[i]!=null && equipment[i].activeSelf!=(i<level))equipment[i].SetActive(i<level);
        }
        Physics.SyncTransforms();
        sampleAt=0;
        UpdateFittings();
        Info($"Site equipment level {level}, pump={level>=2}, lab={level==3}");
    }
    private void FieldNotes(float x){
        FitPartitions(x);
        for(int i=0;i<2;i++)
            for(int j=0;j<4;j++)
                Emitter(x-.464f+.312f*j,15.418f+i*.357f,x<7&&j==3&&i==1);
    }

    private void Regulator(float x){
        // A channel spans the *inside* faces of the two uprights. Leave room
        // for both lamp locking pins in front and the stage 3 filter behind.
        Box("water rail",new(x,1.366f,15.988f),new(1.294f,.086f,.036f),trim);
        foreach(int sign in new[]{-1,1}){
            Box("rail shoe",new(x+sign*.637f,1.366f,15.988f),new(.033f,.096f,.05f),metal);
            foreach(float y in new[]{1.339f,1.393f})
                Fix(new(x+sign*.631f,y,15.963f),Vector3.back,.007f,2);
        }
        RelayClock(x);
        WaterDistributor(x);
    }
    private void HygienePanel(float x, Material inox){
        // Folded stainless splashback, removable filter panel and stand-offs.
        Box("washback",new(x,1.446f,16.085f),new(1.31f,1.01f,.039f),inox);
        Box("upper intake",new(x,1.781f,16.058f),new(1.218f,.226f,.045f),dark);
        for(int i=0;i<8;i++){
            MountedBox("airfoil",new(x,1.685f+.027f*i,16.03f),new(1.206f,.008f,.041f),inox)
                .localRotation=Quaternion.Euler(-26,0,0);
        }
        foreach(int s in new[]{-1,1}){
            Box("airfoil spine",new(x+.402f*s,1.78f,16.003f),new(.019f,.225f,.029f),inox);
            Box("sheet hinge",new(x+.639f*s,1.442f,16.044f),new(.035f,1.006f,.043f),inox);
            foreach(float y in new[]{1.05f,1.31f,1.838f}){
                Box("sheet hinge lug",new(x+.643f*s,y,16.014f),new(.034f,.042f,.028f),inox);
                Fix(new(x+.635f*s,y,16.000f),Vector3.back,.006f,2);
            }
        }
        for(int i=0;i<9;i++){
            float t=x-.546f+.1365f*i;
            Tube(new(t,1.066f,16.071f),new(t,1.589f,16.071f),.013f,inox,12);
        }
    }
}