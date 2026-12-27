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
        internal TextMeshProUGUI Clock,Status;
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
        if(!Unlocked(highlighted))highlighted=focused=0;
        if(BoardOpen)ShowBedView();
        if(complete)BuildHint($"温室 {tier:D2} 级已完工");
    }
    private void BuildHint(string message){
        Info("Construction | "+message);
        if(BoardOpen)BoardNotice(message);
        else SiteNotice(message);
    }
    private void OpenConstruction(){
        if(!BoardOpen||BoardBusy||bedside!=null)return;
        benchPage=false;buildPage=true;tipUntil=0;
        goldPreview=null;revealRecipe=null;askSeed=null;confirm=null;
        nextBedUpdate=nextUiUpdate=0;
    }
    private static string SiteName(int level)=>level switch {
        1=>"土培床",2=>"灌溉系统",_=>"水培间与实验台"
    };
    private static string SiteReward(int level)=>level switch {
        1=>"打开温室大门，启用 01A、01B 两个土培格，可种植七种作物。",
        2=>"接通 02 号土床的水路，增加 02A、02B，四格可同时种植。",
        _=>"增加生菜和迷你黄瓜水培架，实验台可用九种普通鲜品繁育种料。"
    };
    private static string AreaTitle(int type)=>type switch {
        22=>"易碎墙",23=>"健身区",4=>"发电机",8=>"营养部",
        10=>"工作台",6=>"集水器",15=>"照明",7=>"医疗站",_=>"设施 "+type
    };
    private static string RequirementLine(Facility r){
        var need=r.type==22?"拆除完毕":r.need+" 级";
        var enough=r.have>=r.need;
        return $"<color=#{(enough?"8AD4E7":"FF936B")}>{AreaTitle(r.type)}  {need}</color>"+
            (enough?"":r.type==22?"   未完成":$"   当前 {r.have}");
    }
    private void ShowConstruction(NativeList n){
        var view=n.Site;
        var c=state.build;
        var body=new GameObject("Greenhouse · Construction").AddComponent<RectTransform>();
        body.SetParent(n.Frame._currentStageContainer,false);
        body.sizeDelta=new Vector2(870,520);
        var layout=body.gameObject.AddComponent<LayoutElement>();
        layout.minHeight=layout.preferredHeight=520;
        layout.preferredWidth=870;
        void Line(string text,float x,float y,float width,int size=18){
            var label=Label(n,body,x,y,width,42,size);
            label.text=text;
        }
        if(c.level==3){
            Line("温室   /   03      已全部建成",36,38,785,24);
            for(int i=1;i<=3;i++){
                Line($"0{i}     {SiteName(i)}",36,i*112,780,21);
                Line(SiteReward(i),36,i*112+38,790);
            }
        }else{
            Line($"0{c.next}     {SiteName(c.next)}",36,24,788,24);
            Line(SiteReward(c.next),36,69,805);
            if(c.finish>0){
                Line(c.level==0?"正在施工":"正在升级",36,170,280,20);
                view.Clock=Label(n,body,36,219,770,60,32);
                Line(c.level==0?"材料已上交，离线期间继续施工。":"当前床位可继续使用，离线期间继续施工。",36,303,798);
            }else if(c.finish<0){
                Line("温室施工记录异常，已暂停上交。请检查存档。",36,169,785);
            }else{
                for(int i=0;i<c.areas.Length;i++)
                    Line(RequirementLine(c.areas[i]),36+(i%2)*404,130+(i/2)*37,400);
                if(c.materials.All(m=>m.have>=0))ShowMaterials(n,body,c);
                else Line("正在清点仓库物资…",36,239,760);
                string time=c.seconds>=3600?$"{c.seconds/3600} 小时":$"{c.seconds} 秒";
                Line("建造时间     "+time,36,415,300,20);
                view.Status=Label(n,body,36,459,780,34,16);
                view.Ready=c.materials.All(m=>m.have>=m.count)&&c.areas.All(a=>a.have>=a.need);
                view.Confirm=NewButton(n,body,619,410,187,50,c.level==0?"建造":"升级",StartBuilding);
            }
        }
        // AreaScreenSubstrate.Show normally supplies the scroll viewport
        // height. This isolated frame never mutates the selected game stage.
        var frame=n.Frame;
        LayoutRebuilder.ForceRebuildLayoutImmediate(frame._currentStageContainer);
        frame._contentLayout.preferredHeight=Math.Min(frame._maxHeight,layout.preferredHeight+105);
        n.Ready=true;
        Info($"Construction menu: {c.level} -> {c.next}, finish={c.finish}, rows={view.Items.Count}, ready={view.Ready}");
    }

    private void ShowMaterials(NativeList n,RectTransform body,Construction c){
        var prefab=n.Frame._areaSubstrateSettings.Panels[EPanelType.Requirements].Cast<RequirementsPanel>();
        var ui=Obj.Instantiate(prefab,body,false);
        ui.gameObject.SetActive(true);
        Place(ui.transform.Cast<RectTransform>(),0,222,860,174);
        ui._areaContainer.gameObject.SetActive(false);
        ui._traderContainer.gameObject.SetActive(false);
        ui._skillContainer.gameObject.SetActive(false);
        ui._requirementsLabel.gameObject.SetActive(false);
        ui._itemContainer.gameObject.SetActive(true);
        // The prefab nests its item strip under a centre-pivot layout group.
        // Align the strip once to this viewport, independent of the nested pivot.
        var strip=ui._itemContainer.transform.Cast<RectTransform>();
        strip.SetParent(body,false);
        Place(strip,0,230,870,155);
        float left=(870-(c.materials.Length-1)*102-90)*.5f;
        home.RecalculatePlayerItems();
        int i=0;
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
            Place(row.transform.Cast<RectTransform>(),left+i++*102,12,90,140);
            row.Show(ItemUiContext.Instance,home._inventoryController,req,EAreaType.Gym,false);
            var icon=row._itemIconViewFactory;
            icon.ShowInfo(true,true);
            icon.SetCounterText($"{m.have}/{m.count}");
            icon.FulfilledStatus=ok;
        }
    }

    private void DrawConstruction(NativeList n){
        var v=n.Site;
        var c=state.build;
        bool busy=BoardBusy;
        EnableButton(n.Fields,tier>0,!busy);
        EnableButton(n.Bench,tier==3,!busy);
        EnableButton(n.Level,false,false);
        EnableButton(v.Confirm,true,!busy&&v.Ready);
        if(v.Clock!=null){
            long remain=Math.Max(0,c.finish-c.now-(long)(Time.unscaledTime-observedSite));
            string text=remain>0?$"剩余   {remain/3600:D2}:{remain/60%60:D2}:{remain%60:D2}":"正在验收";
            if(v.Clock.text!=text)v.Clock.text=text;
        }
        if(v.Status!=null){
            string text=c.areas.Any(a=>a.have<a.need)?"请先完成前置设施":
                c.materials.Any(m=>m.have<0)?"":!v.Ready?"仓库材料不足":"上交后消耗全部所列材料，施工期间无需供电。";
            if(v.Status.text!=text)v.Status.text=text;
        }
        string note=Time.unscaledTime<tipUntil?notice:tier==3?"":c.finish>0?"施工中":tier==0?"尚未建造":$"当前等级   {tier:D2}";
        if(n.Note.text!=note)n.Note.text=note;
        DressPlantPanel(n.Frame._areaPanel);
    }

    private void StartBuilding(){
        var c=state.build;
        if(!BoardOpen||BoardBusy||menu?.Site?.Ready!=true||c.level>=3||c.finish!=0||
            c.areas.Any(a=>a.have<a.need)||c.materials.Any(m=>m.have<m.count))return;
        if(!FindGarden()||!garden.Schemes.ContainsKey(c.recipe)){
            BuildHint("请确认健身区已建成并重新进入藏身处");return;
        }
        if(home.IsClientBusy){BuildHint("仓库正在结算，请稍后");return;}
        var plan=garden.Schemes[c.recipe].Cast<ProductionScheme>();
        home.RecalculatePlayerItems();
        var need=c.materials.ToDictionary(m=>m.tpl,m=>m.count);
        foreach(var r in plan.requirements){
            var it=r.TryCast<Req>();
            if(it==null){r.TryCast<AreaRequirement>()?.Test(home._areaDataIndex);continue;}
            it.Test(home.AllStashItems);
            if(!it.Fulfilled||!need.Remove(it.TemplateId.ToString(),out var count)||it.IntCount!=count){
                BuildHint("物资已变化，请核对仓库");nextBedUpdate=0;return;
            }
        }
        if(need.Count!=0){BuildHint("建造清单不一致，请确认两端温室版本相同");return;}
        // Native selection + inventory move. Homestead.Start owns all checks and
        // the clock. No fake item in storage and no client production countdown.
        StartOrder(plan,"build",true);
    }
}