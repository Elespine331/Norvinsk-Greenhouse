using EFT;
using EFT.Hideout;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Obj=UnityEngine.Object;
using Req=EFT.Hideout.ItemRequirement;

namespace GreenhouseLab;

internal static class HomeOrders {
    internal static string Id(int level)=>$"67690000000000000000060{level}";
}

internal sealed partial class Room {
    private sealed record Facility(int type,int need,int have);
    private sealed record BuildPart(string tpl,int count,int have);
    private sealed record Construction(int level,int next,int seconds,long finish,long now,string recipe,
        Facility[] areas,BuildPart[] materials);

    private sealed class BuildView {
        internal readonly List<ItemRequirementPanel> Items=new();
        internal TextMeshProUGUI Clock;
        internal Image Progress;
        internal DefaultUIButton Confirm;
        internal bool Ready;
    }
    private bool buildPage;
    private float observedSite;
    private static bool ValidSite(Construction c)=>c!=null && c.level is >=0 and <=3 &&
        c.next==(c.level==3?0:c.level+1) && c.areas!=null && c.materials!=null &&
        (c.level==3 || c.seconds>0 && c.recipe==HomeOrders.Id(c.next) &&
            c.areas.Length is >0 and <=4 && c.materials.Length is >0 and <=8 &&
            c.materials.All(m=>m!=null && m.count>0 && m.tpl?.Length==24) &&
            c.areas.All(a=>a!=null && a.need>0));
    // Invalidate the native requirements only when the bill, status or stock
    // changes. Ticking seconds never instantiate a prefab or scan the inventory.
    private static string SiteKey(Construction c)=>"site/"+c.level+"/"+c.finish+"/"+
        string.Join("/",c.areas.Select(x=>x.have))+"-"+string.Join("/",c.materials.Select(x=>x.have));
    private void ReadSite(Construction c,float now){
        observedSite=now;
        if(tier==c.level)return;
        bool complete=state!=null && c.level>tier && !firstScan;
        ApplySiteLevel(c.level);
        buildPage=benchPage=false;
        goldPreview=null;revealRecipe=null;
        if(!Unlocked(focused))focused=0;
        if(BoardOpen)ShowBedView();
        if(complete)BuildHint(Ui.Built(tier));
    }
    private void BuildHint(string message){
        Info("Construction | "+message);
        if(BoardOpen)BoardNotice(message);
        else SiteNotice(message);
    }
    private void OpenConstruction(){
        if(!BoardOpen||BoardBusy||bedside!=null)return;
        InvalidateRows(menu);
        benchPage=false;buildPage=true;tipUntil=0;
        goldPreview=null;revealRecipe=null;askSeed=null;confirm=null;
        nextBedUpdate=nextUiUpdate=0;
    }
    private static string SiteName(int level)=>level switch {
        1=>Ui.Beds,2=>Ui.Irrigation,_=>Ui.HydroBench
    };
    private static string SiteReward(int level)=>level switch {
        1=>Ui.RewardOne,
        2=>Ui.RewardTwo,
        _=>Ui.RewardThree
    };
    // Use EFT's own stacking, label styles and requirement prefabs. The
    // greenhouse owns its construction order, so the view never calls
    // SelectArea or assigns a fake next stage to a live hideout facility.
    private void ShowConstruction(NativeList n){
        var c=state.build;
        var v=n.Site;
        var frame=n.Frame;
        var panels=frame._areaSubstrateSettings.Panels;
        var parent=frame._currentStageContainer;
        bool atMax=c.level==3;
        bool building=c.finish>0;
        v.Ready=!atMax&&c.finish==0&&c.materials.All(m=>m.have>=m.count)&&c.areas.All(a=>a.have>=a.need);
        var mode=atMax?EAreaStatus.NoFutureUpgrades:c.level==0?
            building?EAreaStatus.Constructing:v.Ready?EAreaStatus.ReadyToConstruct:EAreaStatus.LockedToConstruct:
            building?EAreaStatus.Upgrading:v.Ready?EAreaStatus.ReadyToUpgrade:EAreaStatus.LockedToUpgrade;
        if(frame._areaStatusImage!=null&&frame._areaPanelSettings.StatusAreaMap.TryGetValue(mode,out var face)){
            frame._areaStatusImage.sprite=face;
            frame._areaStatusImage.gameObject.SetActive(face!=null);
        }

        // The next-stage viewport is deliberately disabled. Its action and
        // back buttons can't receive input here. Use the matching footer on
        // the visible stage, and bind only this instance to our handover.
        var footer=frame._nextLevelButton;
        if(!atMax&&c.finish==0){
            v.Confirm=footer;
            footer.SetRawText(c.level==0?Ui.Build:Ui.UpgradeTo(c.next),22);
            Wire(n,footer,StartBuilding);
            EnableButton(footer,true,v.Ready);
        }else if(c.level>0){
            footer.SetRawText(Ui.BackTo(c.level),18);
            Wire(n,footer,()=>SwitchDesk(false));
            EnableButton(footer,true,true);
        }

        if(footer.gameObject.activeSelf)FitButton(footer);
        var description=Obj.Instantiate(panels[EPanelType.Description].Cast<DescriptionPanel>(),parent,false);
        description.gameObject.SetActive(true);
        description._descriptionLabel.text=atMax?Ui.Finished:c.finish<0?Ui.BadRecord:
            building?Ui.BuildingOffline+(c.level>0?Ui.BedsAvailable:""):
            c.level==0?Ui.BuildDesc:
            Ui.UpgradeDesc;
        Ui.Fit(description._descriptionLabel,true);
        if(!atMax&&c.finish==0)ShowRequirements(n,c);
        ShowImprovements(n,c);
        if(!atMax&&c.finish>=0){
            var time=Obj.Instantiate(panels[EPanelType.ConstructionTime].Cast<ConstructionTimePanel>(),parent,false);
            time.gameObject.SetActive(true);
            if(building){
                v.Clock=time._constructTimeLabel;
                foreach(var label in time.GetComponentsInChildren<TextMeshProUGUI>(true))
                    if(label!=v.Clock&&!string.IsNullOrWhiteSpace(label.text)){label.text=Ui.TimeRemaining;Ui.Fit(label);}
                v.Progress=frame._areaPanel.AreaIconCreated?._constructingImage;
            }else{
                time._constructTimeLabel.text=c.seconds%3600==0?Ui.Hours(c.seconds/3600):TimeSpan.FromSeconds(c.seconds).ToString(@"hh\:mm\:ss");
            }
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
        frame._contentLayout.preferredHeight=Math.Min(frame._maxHeight,Math.Max(240,parent.rect.height+80));
        n.Ready=true;
        Info($"Construction menu: {c.level} -> {c.next}, finish={c.finish}, rows={v.Items.Count}, ready={v.Ready}");
    }

    private static string AreaTitle(int type)=>type switch {
        22=>Ui.Wall,23=>Ui.Gym,4=>Ui.Generator,8=>Ui.Kitchen,
        10=>Ui.Workbench,6=>Ui.WaterCollector,15=>Ui.Illumination,7=>Ui.Medstation,_=>Ui.Area(type)
    };

    // The native horizontal group measures unwrapped TMP text before it
    // positions the next badge. Reserve two lines and leave the check its
    // own space even when four prerequisites share the row.
    private static void TwoLineCaption(TextMeshProUGUI label,string title,string detail,float width){
        label.text=title+"\n"+detail;
        label.alignment=TextAlignmentOptions.MidlineLeft;
        label.enableWordWrapping=false;
        var layout=label.GetComponent<LayoutElement>()??label.gameObject.AddComponent<LayoutElement>();
        layout.layoutPriority=2;
        layout.preferredWidth=width;
        layout.minHeight=layout.preferredHeight=48;
        layout.flexibleWidth=0;
        Ui.Fit(label);
    }

    private void ShowRequirements(NativeList n,Construction c){
        var frame=n.Frame;
        var prefab=frame._areaSubstrateSettings.Panels[EPanelType.Requirements].Cast<RequirementsPanel>();
        var ui=Obj.Instantiate(prefab,frame._currentStageContainer,false);
        ui.gameObject.SetActive(true);
        ui._traderContainer.gameObject.SetActive(false);
        ui._skillContainer.gameObject.SetActive(false);
        ui._requirementsLabel.gameObject.SetActive(true);
        ui._requirementsLabel.text=c.level==0?Ui.Requirements:Ui.UpgradeNeeds(c.next);
        Ui.Fit(ui._requirementsLabel);
        // Facility cards share an initially collapsed group with the trader
        // and skill requirements. Expand their ancestors on this clone only.
        for(Transform t=ui._areaContainer;t!=null&&t!=ui.transform;t=t.parent)
            t.gameObject.SetActive(true);
        foreach(var f in c.areas){
            home._areaDataIndex.TryGetValue((EAreaType)f.type,out var data);
            var row=Obj.Instantiate(ui._areaRequirementPanel,ui._areaContainer,false);
            // Use the prerequisite's actual sprite and the required level,
            // even if the player has already exceeded that level.
            ShowStaticBadge(row,data?.Template?.AreaIcon,f.need);
            var fulfilled=f.have>=f.need;
            if(row._fulfilledStatus!=null){
                row._fulfilledStatus.gameObject.SetActive(true);
                row._fulfilledStatus.Show(fulfilled);
            }
            var level=f.type==22?(fulfilled?Ui.Removed:Ui.NotRemoved):Ui.Level(f.need);
            TwoLineCaption(row.AreaName,AreaTitle(f.type),level,c.areas.Length==4?112:148);
            row.AreaName.color=fulfilled?row._fulfilledColor:row._failedColor;
            row.AreaName.gameObject.SetActive(true);
        }

        bool stock=c.materials.All(m=>m.have>=0);
        ui._itemContainer.gameObject.SetActive(stock);
        if(!stock)return;
        home.RecalculatePlayerItems();
        foreach(var m in c.materials){
            bool ok=m.have>=m.count;
            var req=new Req{TemplateId=m.tpl,BaseCount=m.count,IntCount=m.count};
            req.Init(EAreaType.Gym,c.next);
            req.Test(home.AllStashItems);
            req.IntCount=m.count;req.UserItemsCount=m.have;
            req.SetFulfillment(ok);
            var row=Obj.Instantiate(ui._itemRequirementPanel,ui._itemContainer,false);
            n.Site.Items.Add(row);
            row.gameObject.SetActive(true);
            row.Show(ItemUiContext.Instance,home._inventoryController,req,EAreaType.Gym,false);
            var icon=row._itemIconViewFactory;
            icon.ShowInfo(true,true);
            icon.SetCounterText($"{m.have}/{m.count}");
            icon.FulfilledStatus=ok;
        }
    }

    private void ShowImprovements(NativeList n,Construction c){
        var frame=n.Frame;
        var prefab=frame._areaSubstrateSettings.Panels[EPanelType.Bonuses].Cast<BonusesPanel>();
        var group=Obj.Instantiate(prefab._positiveBonusesPanel,frame._currentStageContainer,false);
        group.gameObject.SetActive(true);
        group._bonusesLabel.text=c.level==3?Ui.Bonuses:Ui.Unlocks;
        Ui.Fit(group._bonusesLabel);
        for(int i=c.level==3?1:c.next;i<=(c.level==3?3:c.next);i++){
            var row=Obj.Instantiate(group._bonusPanel,group._container,false);
            row.gameObject.SetActive(true);
            row._icon.sprite=PlantSprite();
            row._icon.preserveAspect=true;
            var effect=i switch {1=>Ui.SoilOne,2=>Ui.SoilTwo,_=>Ui.HydroTwo};
            var tint=ColorUtility.ToHtmlStringRGB(row._effect.color);
            row._effect.gameObject.SetActive(false);
            row._description.richText=true;
            TwoLineCaption(row._description,SiteName(i),$"<color=#{tint}>{effect}</color>",300);
            row._hint=SiteReward(i);
        }
    }

    private static void CloseConstruction(BuildView view){
        foreach(var row in view.Items)if(row!=null)row.Close();
    }

    private void DrawConstruction(NativeList n){
        var v=n.Site;
        var c=state.build;
        bool busy=BoardBusy;
        EnableButton(n.Fields,tier>0,!busy);
        EnableButton(n.Bench,tier==3,!busy);
        EnableButton(n.Level,false,false);
        if(v.Confirm!=null)EnableButton(v.Confirm,true,!busy&&v.Ready);
        else EnableButton(n.Frame._nextLevelButton,tier>0,!busy);
        DressPlantPanel(n.Frame._areaPanel);
        string status=tier==3?Ui.MaxLevel:c.finish<0?Ui.Paused:
            c.areas.Any(a=>a.have<a.need)?Ui.AreasNeeded:c.materials.Any(m=>m.have<0)?Ui.Checking:
            !v.Ready?Ui.NoMaterials:tier==0?Ui.CanBuild:Ui.CanUpgrade;
        if(v.Clock!=null){
            long remain=Math.Max(0,c.finish-c.now-(long)(Time.unscaledTime-observedSite));
            float fraction=Mathf.Clamp01(1-(float)remain/c.seconds);
            string text=remain>0?$"{remain/3600:D2}:{remain/60%60:D2}:{remain%60:D2}":Ui.Finalizing;
            if(v.Clock.text!=text)v.Clock.text=text;
            status=remain==0?Ui.Finalizing:(tier==0?Ui.Constructing:Ui.Upgrading)+$"   {Mathf.FloorToInt(100*fraction)}%";
            if(v.Progress!=null){
                v.Progress.gameObject.SetActive(true);
                v.Progress.fillAmount=fraction;
            }
        }
        string note=Time.unscaledTime<tipUntil?notice:!Layout.Physical?Layout.Note:status;
        if(n.Note.text!=note)n.Note.text=note;
    }

    private void StartBuilding(){
        var c=state.build;
        if(!BoardOpen||BoardBusy||menu?.Site?.Ready!=true||c.level>=3||c.finish!=0||
            c.areas.Any(a=>a.have<a.need)||c.materials.Any(m=>m.have<m.count))return;
        if(!FindGarden()||!garden.Schemes.ContainsKey(c.recipe)){
            BuildHint(Ui.CheckGym);return;
        }
        if(home.IsClientBusy){BuildHint(Ui.Busy);return;}
        var plan=garden.Schemes[c.recipe].Cast<ProductionScheme>();
        home.RecalculatePlayerItems();
        var need=c.materials.ToDictionary(m=>m.tpl,m=>m.count);
        foreach(var r in plan.requirements){
            var it=r.TryCast<Req>();
            if(it==null){r.TryCast<AreaRequirement>()?.Test(home._areaDataIndex);continue;}
            it.Test(home.AllStashItems);
            if(!it.Fulfilled||!need.Remove(it.TemplateId.ToString(),out var count)||it.IntCount!=count){
                BuildHint(Ui.StockChanged);nextBedUpdate=0;return;
            }
        }
        if(need.Count!=0){BuildHint(Ui.Mismatch);return;}
        // Native selection + inventory move. Homestead.Start owns all checks and
        // the clock. No fake item in storage and no client production countdown.
        StartOrder(plan,"build",true);
    }
}
