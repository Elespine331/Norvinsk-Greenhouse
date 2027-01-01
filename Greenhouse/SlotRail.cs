using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GreenhouseLab;

internal sealed partial class Room {
    private sealed class SlotCell {
        internal SlotId Id;
        internal Button Button;
        internal UnityAction Click;
        internal Image Rim,Title,Icon,Progress,Track;
        internal TextMeshProUGUI Code,Status,Crop,Detail,Percent;
        internal int IconCrop=int.MinValue,Seconds=-1;
        internal bool Chosen;
    }

    private static Color Ink(int rgb,byte a=255)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,a);
    private static Image Plate(Transform parent,string name,float x,float y,float width,float height,Color color){
        var obj=new GameObject(name){layer=parent.gameObject.layer};
        var rect=obj.AddComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
        rect.anchoredPosition=new Vector2(x,-y);
        rect.sizeDelta=new Vector2(width,height);
        var image=obj.AddComponent<Image>();
        image.raycastTarget=false;
        image.color=color;
        return image;
    }
    private TextMeshProUGUI SlotText(NativeList n,Transform parent,int x,int y,int w,int h,int size,
        TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft){
        var label=Label(n,parent,x,y,w,h,size);
        label.alignment=align;
        label.enableWordWrapping=false;
        label.enableAutoSizing=true;
        label.fontSizeMax=size;label.fontSizeMin=12;
        label.overflowMode=TextOverflowModes.Ellipsis;
        return label;
    }
    private static void Caption(TextMeshProUGUI label,string value,int color){
        if(label.text!=value)label.text=value;
        var ink=Ink(color);
        if(label.color!=ink)label.color=ink;
    }
    private static string SoilTitle=>Ui.Pick("土培","Soil","Грядки");
    private static string WaterTitle=>Ui.Pick("水培","Hydroponics","Гидропоника");
    private static string SlotCode(SlotId id)=>BedNames[id.Index];
    private static string SlotStatus(LotState status)=>status switch{
        LotState.Locked=>Ui.Pick("未解锁","Locked","Закрыто"),
        LotState.Empty=>Ui.Pick("空闲","Empty","Свободно"),
        LotState.Retained=>Ui.Pick("待续种","Next crop","Новый цикл"),
        LotState.Paused=>Ui.Pick("暂停","Paused","Пауза"),
        LotState.Mature=>Ui.Pick("成熟","Ready","Созрело"),
        _=>Ui.Pick("生长中","Growing","Рост")
    };
    private static string CycleName(int number)=>number switch{
        1=>Ui.Pick("首茬","1st crop","1-й сбор"),
        2=>Ui.Pick("二茬","2nd crop","2-й сбор"),
        _=>Ui.Pick("三茬","3rd crop","3-й сбор")
    };
    private string SlotCaption(SlotState slot){
        var group=slot.Id.Index<PlantOptions.SoilSlots?SoilTitle:WaterTitle;
        string text=slot.Crop<0
            ? Ui.Pick("可种植作物","Crops","Культуры")
            : CropLabel(slot.Crop)+"   ·   "+CycleName(slot.Batch);
        var caption=group+"  "+SlotCode(slot.Id)+"    "+text;
        if(!slot.Occupied)return caption;
        if(slot.Status==LotState.Paused)return caption+"   ·   "+Ui.NoPower;
        var b=state.beds[slot.Id.Index];
        if(b.gold)caption+="   ·   G-02";
        if(b.choice>0)caption+="   ·   "+Ui.Grade(b.choice);
        if(b.tended)return caption+Ui.CareDone;
        return slot.Running&&!MayTend(b)?caption+Ui.CareAfter:caption;
    }
    private int Remaining(SlotState s){
        // The workbench clock can lag the server after loading stalls. Mirror its
        // estimate for this exact scheme. Pauses and payouts stay server-authoritative.
        if(s.Status==LotState.Growing&&garden?.ProducingItems is {} items){
            var recipe=state.beds[s.Id.Index].recipe;
            if(!string.IsNullOrEmpty(recipe)&&items.TryGetValue(recipe,out var item)&&item?.SchemeId==recipe)
                return Math.Clamp(item.EstimatedTimeInt,0,s.Total);
        }
        return s.Left((int)(Time.unscaledTime-observedSite));
    }
    private static int Progress(SlotState s,int left)=>(int)Math.Clamp((s.Total-left)*100L/Math.Max(1,s.Total),0,99);
    private static string Duration(int left)=>$"{left/3600:D2}:{left/60%60:D2}:{left%60:D2}";
    private void CreateSlots(NativeList n,Transform toolbar){
        // AreaPanel uses 1920x1080 design units. Stay outside the native scroll mask.
        // The frame owns this entire rail and its delegates, including during production swaps.
        int count=FarmSpecies.Slots;
        // Same sprites as the adjacent substrate. Tint only the backing images, never
        // the whole canvas (the crop, Bender labels and selection must stay legible).
        var fader=n.Frame.transform.Find("Fader")?.GetComponent<Image>();
        var edge=n.Frame.transform.Find("Border")?.GetComponent<Image>();
        const float height=668;
        var root=Plate(toolbar,"Greenhouse · Slots",-327,101,298,height,Ink(0x000000,169));
        if(fader!=null){root.sprite=fader.sprite;root.type=fader.type;}
        if(edge!=null&&edge.sprite!=null){
            var border=Plate(root.transform,"Border",-2,-2,302,height+4,Color.white);
            border.sprite=edge.sprite;border.type=edge.type;border.fillCenter=false;
        }
        root.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
        root.raycastTarget=true;
        void Heading(int top,string text){
            var stripe=Plate(root.transform,"Section",7,top,284,30,Ink(0xffffff,31));
            if(fader!=null){stripe.sprite=fader.sprite;stripe.type=fader.type;}
            Caption(SlotText(n,stripe.transform,10,0,262,29,18),text,0xe7e5d4);
        }
        Heading(6,SoilTitle);
        Heading(430,WaterTitle);
        n.Cells=new SlotCell[count];
        for(int j=0;j<count;++j){
            var id=new SlotId(j);
            var cell=n.Cells[j]=new SlotCell{Id=id};
            int y=42+96*j+(j>=4?40:0);
            var body=Plate(root.transform,"Slot "+SlotCode(id),7,y,284,90,Ink(0x080807,66));
            body.raycastTarget=true;
            var button=cell.Button=body.gameObject.AddComponent<Button>();
            button.targetGraphic=body;
            var colors=button.colors;
            colors.highlightedColor=new Color(1,1,1,.32f);
            colors.pressedColor=new Color(1,1,1,.12f);
            colors.selectedColor=Color.white;
            colors.fadeDuration=.06f;
            button.colors=colors;
            cell.Click=(System.Action)(()=>SelectSlot(n,id));
            button.onClick.AddListener(cell.Click);
            var p=body.transform;
            cell.Rim=Plate(p,"Selection",0,0,3,90,Color.clear);
            Plate(p,"Separator",0,89,284,1,Ink(0xb6c1c7,46));
            var icon=Plate(p,"Item",10,10,67,67,Ink(0x000000,81));
            // A Unity Image with no sprite renders a solid quad.
            cell.Icon=Plate(icon.transform,"Crop",2,2,63,63,Color.clear);
            cell.Icon.enabled=false;
            // UGUI shrinks a portrait sprite towards its pivot. Keep the
            // original 63x63 hit-free image centered inside the 67x67 plate.
            var art=cell.Icon.rectTransform;
            art.anchorMin=art.anchorMax=art.pivot=new Vector2(.5f,.5f);
            art.anchoredPosition=Vector2.zero;
            cell.Icon.preserveAspect=true;
            cell.Title=Plate(p,"Slot header",87,6,187,28,Ink(0x000000,96));
            cell.Code=SlotText(n,p,95,5,55,30,19);
            cell.Status=SlotText(n,p,147,5,119,30,17,TextAlignmentOptions.MidlineRight);
            cell.Crop=SlotText(n,p,93,35,178,25,18);
            cell.Detail=SlotText(n,p,93,59,129,22,17);
            cell.Percent=SlotText(n,p,217,59,53,22,16,TextAlignmentOptions.MidlineRight);
            cell.Track=Plate(p,"Track",90,83,182,2,Ink(0x9aa2a6,90));
            cell.Progress=Plate(cell.Track.transform,"Elapsed",0,0,182,2,Ink(0xbac6cd));
        }
    }

    private static void InvalidateRows(NativeList n){
        if(n==null)return;
        n.Ready=false;n.Visit=null;
        if(n.Canvas!=null)n.Canvas.interactable=n.Canvas.blocksRaycasts=false;
    }
    private void SelectSlot(NativeList n,SlotId id){
        if(menu!=n||!BoardOpen||BoardBusy||!n.Ready||
            ReadSlot(id).Status==LotState.Locked||!benchPage&&n.Site==null&&SelectedSlot==id)return;
        InvalidateRows(n);
        focused=id.Index;
        askSeed=null;confirm=null;goldPreview=revealRecipe=null;
        buildPage=benchPage=false;tipUntil=nextUiUpdate=0;
        Info("Overview selected "+SlotCode(id));
    }
    private void DrawSlots(NativeList n,bool busy){
        int growing=0,mature=0;
        foreach(var c in n.Cells){
            var s=ReadSlot(c.Id);
            bool active=!buildPage&&n.Site==null&&!benchPage&&SelectedSlot==c.Id,locked=s.Status==LotState.Locked;
            bool usable=!locked&&n.Ready&&!busy;
            if(c.Button.interactable!=usable)c.Button.interactable=usable;
            if(s.Running)++growing;
            if(s.Status==LotState.Mature)++mature;
            int ink=s.Status switch{
                LotState.Mature=>0xb6df78,LotState.Paused or LotState.Retained=>0xfbd58f,
                LotState.Locked=>0x93999a,_=>0xc1c8ca
            };
            if(c.Chosen!=active){
                c.Chosen=active;
                c.Rim.color=active?Ink(0xe7e5d4):Color.clear;
                c.Title.color=active?Ink(0xc3c5bb,60):Ink(0x000000,96);
                c.Button.targetGraphic.color=active?Ink(0xc3c5bb,26):Ink(0x080807,66);
            }
            Caption(c.Code,SlotCode(c.Id),active?0xffffff:0xe4ebec);
            Caption(c.Status,SlotStatus(s.Status),active&&s.Running?0xf0f2ef:ink);
            if(c.IconCrop!=s.Crop){
                var sprite=s.Crop>=0?PackArt.SlotIcon(FarmSpecies.ItemId(s.Crop,2)):null;
                c.Icon.sprite=sprite!=null?sprite:PlantSprite();
                c.Icon.color=Ink(0xffffff,(byte)(sprite!=null?255:locked?22:58));
                c.Icon.enabled=c.Icon.sprite!=null;
                // A late icon index can still replace the dim seedling on the next regular draw.
                if(s.Crop<0||sprite!=null||PackArt.IconsReady)c.IconCrop=s.Crop;
            }
            string crop=locked?Ui.Level(s.Id.Level):s.Crop>=0?CropLabel(s.Crop):
                Ui.Pick("选择作物","Select crop","Выбрать");
            Caption(c.Crop,crop,locked?0x96999b:0xd8d8ce);
            if(c.Track.gameObject.activeSelf!=s.Running)c.Track.gameObject.SetActive(s.Running);
            if(s.Running){
                int left=Remaining(s);
                int percent=Progress(s,left);
                if(left!=c.Seconds){
                    c.Seconds=left;
                    Caption(c.Detail,Duration(left),ink);
                    Caption(c.Percent,percent+"%",0xb8c2c7);
                    c.Progress.rectTransform.sizeDelta=new Vector2(182*percent/100f,2);
                }
            }else{
                c.Seconds=-1;
                Caption(c.Detail,s.Crop<0?"":CycleName(s.Batch),ink);
                Caption(c.Percent,"",ink);
            }
        }
        string summary=state.power
            ?Ui.Pick($"生长中 {growing}    可收获 {mature}",$"Growing {growing}   Ready {mature}",$"Рост {growing}   Созрело {mature}")
            :Ui.Pick($"暂停 {growing}    可收获 {mature}",$"Paused {growing}   Ready {mature}",$"Пауза {growing}   Созрело {mature}");
        if(n.Summary!=null)Caption(n.Summary,summary,state.power?0xcad6dc:0xfbd58f);
    }
}
