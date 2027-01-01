using EFT;
using EFT.Hideout;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Obj=UnityEngine.Object;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace GreenhouseLab;

// All facility chrome, production lines, icons, hover, favorite, buy, search
// and scrolling come from the player's current hideout screen prefabs.
internal sealed partial class Room {
    private void BuildDesk(){
        // Reference transform only. Existing rail & map positioning use 1920x1080 units.
        var marker=new GameObject("Greenhouse coordinates");
        uiRoot=marker.AddComponent<RectTransform>();
        uiRoot.SetParent(screen.transform,false);
        uiRoot.anchorMin=uiRoot.anchorMax=uiRoot.pivot=new Vector2(.5f,.5f);
        uiRoot.sizeDelta=new Vector2(1920,1080);
        ScaleBoard();uiRoot.gameObject.SetActive(false);
        PlantSprite();
    }

    // Only substitute the row the player armed. The native handover, clock
    // and icon counts all use the same scheme, including after a reload.
    private string goldPreview,revealRecipe;
    private sealed record Entry(string Recipe,int Slot,int Crop,bool Bench,bool Gold=false,int Units=0,bool PreviewOnly=false);
    private sealed class NativeList {
        internal AreaScreenSubstrate Frame;
        internal Action RestoreOverview;
        internal ProductionPanel Panel;
        internal Il2CppSystem.Threading.Tasks.Task Opening;
        internal readonly Dictionary<string,Entry> Offers=new();
        internal readonly Dictionary<IntPtr,NativeLine> Lines=new();
        internal readonly List<Il2CppSystem.Action> Actions=new();
        internal Il2CppSystem.Action<AreaData> AreaAction;
        internal Il2CppSystem.Action Close;
        internal DefaultUIButton Fields,Bench,Level;
        internal SlotCell[] Cells;
        internal Image ActiveTab;
        internal TextMeshProUGUI TabCaption;
        internal TextMeshProUGUI Summary,Footer;
        internal DefaultUIButton Alternative;
        internal NativeLine Current;
        internal SlotId Owner;
        internal Snapshot Seen;
        internal string Preview,Language;
        internal long Started;
        internal int LevelSeen,ToolbarActions;
        internal bool BenchPage;
        internal BuildView Site;
        internal TextMeshProUGUI Note;
        internal CanvasGroup Canvas;
        internal MarketVisit Visit;
        internal bool Ready,Revealed;
        internal int Checks;
        internal string Key;
    }
    private sealed class NativeLine {
        internal Entry Offer;
        internal ProduceView Row;
        internal DefaultUIButton Extra;
        internal TextMeshProUGUI Id,Grade;
        internal Il2CppSystem.Action Start,Take;
        internal Il2CppSystem.Action<bool> Buy,OriginalBuy;
        internal Il2CppSystem.Action<string> ForwardStart,ForwardTake;
    }
    private NativeList menu;
    private readonly List<NativeList> retired=new();
    private List<Entry> Offers(){
        var list=new List<Entry>();
        if(benchPage){
            if(state.bench!=null)foreach(var b in state.bench)list.Add(new(b.recipe,-1,b.crop,true));
            return list;
        }
        var slot=ReadSlot(SelectedSlot);
        if(slot.Status==LotState.Locked)return list;
        var bed=state.beds[focused];
        foreach(var plan in state.schemes){
            if(plan.slot!=focused||plan.batch!=bed.next||bed.crop>=0&&plan.crop!=bed.crop)continue;
            bool gold=bed.batch>0?bed.gold:goldPreview!=null&&goldPreview==plan.goldRecipe;
            string recipe=bed.batch>0?bed.recipe:gold?plan.goldRecipe:plan.recipe;
            list.Add(new(recipe,focused,plan.crop,false,gold,plan.units));
        }
        if(goldPreview!=null&&!list.Any(x=>x.Recipe==goldPreview))goldPreview=null;
        return list;
    }
    // ProductionPanel owns the same searchable list and the same live row as a workbench.
    // These additional rows are for browsing only. Never add them to a transaction menu.
    private List<Entry> DisplayRows(){
        var rows=Offers();
        if(benchPage||rows.Count!=1)return rows;
        var slot=ReadSlot(SelectedSlot);
        if(!slot.Occupied)return rows;
        int i=slot.Id.Index;
        foreach(var p in state.schemes)
            if(p.slot==i&&p.batch==1&&p.crop!=slot.Crop)
                rows.Add(new(p.recipe,i,p.crop,false,Units:p.units,PreviewOnly:true));
        return rows;
    }
    private void RefreshNative(){
        float now=Time.unscaledTime;
        nextUiUpdate=now+.25f;
        if(!BoardOpen||state==null)return;
        if(state.build==null)return;
        bool construction=state.build.level==0||buildPage;
        if(!FindGarden()&&(!construction||home==null))return;
        if(askSeed!=null&&now>=seedUntil)askSeed=null;
        var n=menu;
        var owner=SelectedSlot;
        // A new receipt may update all clocks, but it need not rebuild any controls.
        if(n==null||!ReferenceEquals(n.Seen,state)||n.Owner!=owner||n.Preview!=goldPreview||n.BenchPage!=benchPage||
           n.Language!=Ui.Language||construction!=(n.Site!=null)){
            var offers=construction?new List<Entry>():DisplayRows();
            long started=construction||benchPage?0:ReadSlot(owner).Started;
            string key=construction?SiteKey(state.build):
                state.build.level+(benchPage?"b":"p")+started+"/"+string.Join("/",offers.Select(o=>o.Recipe));
            if(!construction&&(offers.Count==0||offers.Any(o=>!garden.Schemes.ContainsKey(o.Recipe)))){
                CloseGreenhouse();SiteNotice(Ui.MissingPlans);return;
            }
            bool keep=!construction&&n!=null&&n.Site==null&&n.Language==Ui.Language&&
                n.LevelSeen==state.build.level&&
                n.Frame!=null&&n.Opening?.IsCompleted==true&&!n.Opening.IsFaulted&&!n.Opening.IsCanceled;
            if(n==null||key!=n.Key||owner!=n.Owner||n.Language!=Ui.Language||n.LevelSeen!=state.build.level||n.BenchPage!=benchPage){
                if(keep)ResetProduction(n);
                else{
                    CloseNative();
                    n=menu=new NativeList{Site=construction?new BuildView():null};
                }
                n.Key=key;n.Owner=owner;n.Started=started;n.Language=Ui.Language;n.LevelSeen=state.build.level;
                n.BenchPage=benchPage;
                foreach(var offer in offers)n.Offers.Add(offer.Recipe,offer);
                if(keep)ShowProduction(n);
                else ShowNative(n);
            }
            n.Seen=state;n.Preview=goldPreview;
        }
        if(n.Frame==null)return;
        if(n.Site!=null){DrawConstruction(n);if(n.Cells!=null)DrawSlots(n,BoardBusy);return;}
        if(n.Opening!=null&&!n.Opening.IsCompleted){nextUiUpdate=now+.04f;return;}
        if(n.Opening!=null && (n.Opening.IsFaulted||n.Opening.IsCanceled))
            throw new InvalidOperationException("Production panel: "+n.Opening.Exception?.Message);
        if(!n.Ready){
            BindRows(n);
            if(!n.Ready){nextUiUpdate=now+.08f;return;}
            nextUiUpdate=now+.04f;
        }else if(!n.Revealed){
            n.Revealed=true;
            if(revealRecipe!=null&&!benchPage)RevealBed(n);
            else{
                var scroll=n.Panel.GetComponentInParent<ScrollRect>();
                if(scroll!=null){scroll.StopMovement();scroll.verticalNormalizedPosition=1;}
            }
            revealRecipe=null;
        }
        DrawNative(n);
    }
    private void ShowNative(NativeList n){
        var area=garden?.AreaData;
        if(area==null && n.Site!=null)foreach(var a in home.AreaDatas)
            if(a.Template.Type==EAreaType.Gym){area=a;break;}
        if(area==null||area.Template.Type!=EAreaType.Gym)throw new InvalidOperationException("Missing producer area");
        var parent=screen._areaScreenContainer;
        var frame=n.Frame=Obj.Instantiate(screen._areaSubstrateTemplate,parent,false);
        frame.name="Greenhouse · AreaScreenSubstrate";
        n.Close=(System.Action)(()=>{if(menu==n)CloseGreenhouse();});
        n.AreaAction=(System.Action<AreaData>)(_=>{});
        frame.Init(home._inventoryController,screen._session,n.AreaAction,n.Close);
        frame.gameObject.SetActive(true);
        frame.transform.SetAsLastSibling();
        if(Layout.Annex)n.RestoreOverview=HeRooms.ShowFacility(frame);
        // SelectArea writes to Stage.Interactions. Keep that stage unchanged,
        // and supply the native production panel with its own view-only recipe array.
        // NextLevel's transparent scroll viewport is a sibling of the
        // current one. Hiding only its recipe content still eats all input.
        frame._nextStageGroup.blocksRaycasts=frame._nextStageGroup.interactable=false;
        frame._nextStageGroup.gameObject.SetActive(false);
        frame._nextStageContainer.gameObject.SetActive(false);
        frame._currentStageContainer.gameObject.SetActive(true);
        frame._currentStageGroup.alpha=1;
        frame._currentStageGroup.interactable=frame._currentStageGroup.blocksRaycasts=true;
        frame._nextLevelButton.gameObject.SetActive(false);
        frame._currentLevelButton.gameObject.SetActive(false);
        frame._actionButton.gameObject.SetActive(false);
        frame._areaDetailsPanel.gameObject.SetActive(false);
        // This header and the prerequisite cards are short-lived previews.
        // A live AreaPanel.Show subscribes the icon to the real facility's
        // selection event. Even one retired icon can break the next selection.
        ShowStaticBadge(frame._areaPanel,PlantSprite(),state.build.level);
        DressPlantPanel(frame._areaPanel);
        var toolbar=frame._areaPanel.transform;
        // The disabled AreaPanel template carries a sample generator status.
        var sample=toolbar.Find("Labels/StatusPanel/ImportantDetails");
        if(sample!=null)sample.gameObject.SetActive(false);
        var title=frame._areaPanel.AreaName;
        title.rectTransform.SetParent(toolbar,false);
        Place(title.rectTransform,96,0,223,43);
        title.alignment=TextAlignmentOptions.MidlineLeft;
        title.enableWordWrapping=false;
        title.enableAutoSizing=true;title.fontSizeMin=15;title.fontSizeMax=30;
        n.Fields=NewButton(n,toolbar,318,2,119,40,Ui.Plant,()=>SwitchDesk(false));
        n.Bench=NewButton(n,toolbar,448,2,135,40,Ui.Bench,()=>SwitchDesk(true));
        NewButton(n,toolbar,590,2,118,40,Ui.Kitchen,ToKitchen);
        n.Level=NewButton(n,toolbar,715,2,128,40,Ui.Upgrade,OpenConstruction);
        n.Note=SlotText(n,toolbar,335,48,569,32,16);
        if(n.Site!=null){
            CreateSlots(n,toolbar);
            if(state.build.level>0)n.Summary=SlotText(n,toolbar,96,48,229,32,17);
            ShowConstruction(n);
            if(n.Cells!=null)frame._contentLayout.preferredHeight=frame._maxHeight;
            return;
        }
        n.ActiveTab=Plate(toolbar,"Selected section",318,4,119,36,Ink(0xb6c1c7,43));
        n.ActiveTab.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
        n.TabCaption=SlotText(n,n.ActiveTab.transform,4,0,111,36,18,TextAlignmentOptions.Midline);
        n.Summary=SlotText(n,toolbar,96,48,229,32,17);
        CreateSlots(n,toolbar);
        // Keep cultivation-specific actions in the existing facility footer. The
        // producer's own buttons, item grid and progress widgets stay in their prefab.
        var bottom=frame.transform.Find("Content/CurrentLevel/BottomPanel");
        if(bottom!=null){
            n.Footer=SlotText(n,bottom,22,3,704,44,18);
            n.Alternative=NewButton(n,bottom,740,3,180,44,Ui.Tend,()=>{
                if(n.Current is {} line&&line.Row!=null&&line.Row.gameObject.activeInHierarchy)
                    ClickNative(line,false,true);
            });
            EnableButton(n.Alternative,false,false);
        }
        n.ToolbarActions=n.Actions.Count;
        ShowProduction(n);
    }

    // Retain the facility frame, sidebar and toolbar. Never patch the native facility,
    // move rows between schemes or keep the old scroll position / filter on a new slot.
    private static void ResetProduction(NativeList n){
        InvalidateRows(n);
        ReleasePurchases(n);
        n.Panel.gameObject.SetActive(false);
        n.Panel.Close();
        Obj.Destroy(n.Panel.gameObject);
        n.Panel=null;n.Canvas=null;n.Opening=null;n.Current=null;
        EnableButton(n.Alternative,false,false);
        if(n.Footer!=null)n.Footer.text="";
        n.Offers.Clear();n.Lines.Clear();n.Revealed=false;n.Checks=0;
        n.Actions.RemoveRange(n.ToolbarActions,n.Actions.Count-n.ToolbarActions);
    }
    private void ShowProduction(NativeList n){
        // Paint all six cells from the snapshot before EFT starts its asynchronous list.
        // Input stays locked until every row has its guarded handlers.
        DrawSlots(n,true);
        var frame=n.Frame;
        var area=garden.AreaData;
        var template=frame._areaSubstrateSettings.Panels[EPanelType.Production].Cast<ProductionPanel>();
        var panel=n.Panel=Obj.Instantiate(template,frame._currentStageContainer,false);
        panel.name="Greenhouse · ProductionPanel";
        panel.gameObject.SetActive(true);
        n.Canvas=panel.gameObject.AddComponent<CanvasGroup>();
        n.Canvas.interactable=n.Canvas.blocksRaycasts=false;
        var src=n.Offers.Keys.Select(k=>garden.Schemes[k].Cast<BaseHideoutScheme>()).ToArray();
        var data=new RelatedProduction(EPanelType.Production){Data=new Il2CppReferenceArray<BaseHideoutScheme>(src)};
        home.RecalculatePlayerItems();
        n.Opening=panel.Show(data,area.CurrentStage,ELevelType.Current,area,home._inventoryController,screen._session);
        Info($"Native area opened, page={(benchPage?"bench":SlotCode(n.Owner))}, recipes={src.Length}");
    }
    private static void ShowStaticBadge(AreaPanel panel,Sprite sprite,int level){
        panel.enabled=false;
        panel.gameObject.SetActive(true);
        var icon=Obj.Instantiate(panel._areaIcon,panel._iconImageContainer,false);
        panel.AreaIconCreated=icon;
        icon.gameObject.SetActive(true);
        if(icon._iconCanvasGroup!=null)icon._iconCanvasGroup.alpha=1;
        if(icon.BackgroundImage!=null&&icon.DefaultSprite!=null)icon.BackgroundImage.sprite=icon.DefaultSprite;
        icon._areaIconImage.sprite=sprite;
        icon._areaIconImage.preserveAspect=true;
        icon._areaIconImage.gameObject.SetActive(sprite!=null);
        if(icon._currentAreaLevel!=null){
            icon._currentAreaLevel.text=level.ToString("D2");
            icon._currentAreaLevel.gameObject.SetActive(true);
        }
        if(icon._nextAreaLevel!=null)icon._nextAreaLevel.gameObject.SetActive(false);
        if(icon._hoverBorder!=null)icon._hoverBorder.gameObject.SetActive(false);
        if(icon._selectedBorder!=null)icon._selectedBorder.gameObject.SetActive(false);
        if(panel._statusObject!=null)panel._statusObject.SetActive(false);
        panel.AreaName.gameObject.SetActive(true);
    }
    private static void Place(RectTransform r,float x,float y,float w,float h){
        var layout=r.GetComponent<LayoutElement>()??r.gameObject.AddComponent<LayoutElement>();
        layout.ignoreLayout=true;
        var fit=r.GetComponent<ContentSizeFitter>();if(fit!=null)fit.enabled=false;
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
        r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
    }
    private TextMeshProUGUI Label(NativeList n,Transform p,float x,float y,float w,float h,int size){
        var label=Obj.Instantiate(n.Frame._areaPanel.AreaName,p,false);
        label.name="Greenhouse · annotation";
        label.gameObject.SetActive(true);
        Place(label.rectTransform,x,y,w,h);
        label.enableAutoSizing=false;label.fontSize=size;
        Ui.Fit(label,h>=50||w>=500);
        label.alignment=TextAlignmentOptions.MidlineLeft;label.raycastTarget=false;label.text="";
        return label;
    }
    private DefaultUIButton NewButton(NativeList n,Transform parent,float x,float y,float w,float h,string caption,Action action){
        var b=Obj.Instantiate(n.Frame._actionButton,parent,false);
        b.name="Greenhouse · "+caption;
        b.gameObject.SetActive(true);
        Place(b.transform.Cast<RectTransform>(),x,y,w,h);
        b.SetRawText(caption,18);FitButton(b);b.Interactable=true;
        Wire(n,b,action);
        return b;
    }
    private Il2CppSystem.Action Wire(NativeList n,DefaultUIButton button,Action action){
        Il2CppSystem.Action handler=(System.Action)(()=>{
            if(menu!=n || !BoardOpen || BoardBusy || !n.Ready)return;
            try{action();}catch(Exception e){UiFailure(e);}
        });
        n.Actions.Add(handler);
        // One dispatch point on this instance only. Native StartProducing would
        // otherwise send its own transaction before calling the panel callback.
        button._button.OnClickField=handler;
        return handler;
    }

    private void BindRows(NativeList n){
        ++n.Checks;
        var panel=n.Panel;
        var frame=n.Frame;
        var views=panel._container.GetComponentsInChildren<ProduceView>(true);
        foreach(var row in views){
            if(row==null||row.Scheme==null||n.Lines.ContainsKey(row.Pointer))continue;
            if(!n.Offers.TryGetValue(row.Scheme._id,out var entry)){
                row.gameObject.SetActive(false);
                continue;
            }
            var item=new NativeLine{Offer=entry,Row=row};
            n.Lines.Add(row.Pointer,item);
            BindPurchase(n,item);
            item.Start=Wire(n,row._startButton,()=>ClickNative(item,false,false));
            item.Take=Wire(n,row._getItemsButton,()=>ClickNative(item,true,false));
            // The view may reinstall its own listener when a live timer finishes.
            // Route both paths through the order guard on this row only.
            item.ForwardStart=(System.Action<string>)(id=>{if(id==entry.Recipe)item.Start.Invoke();});
            item.ForwardTake=(System.Action<string>)(id=>{if(id==entry.Recipe)item.Take.Invoke();});
            row.OnStartProducing=item.ForwardStart;
            row.OnGetProducedItems=item.ForwardTake;
            if(entry.PreviewOnly){
                // The producer can permit parallel orders in other slots. Even when the
                // inventory changes, this read-only Start must not inherit that permission.
                var block=row._startButton.GetComponent<CanvasGroup>()??row._startButton.gameObject.AddComponent<CanvasGroup>();
                block.interactable=block.blocksRaycasts=false;
                EnableButton(row._startButton,true,false);
            }else if(!entry.Bench&&n.Started>0){
                n.Current=item;
                item.Extra=n.Alternative;
                row.transform.SetAsFirstSibling();
            }else if(!entry.Bench){
                // Leave a gutter before the native favourite and purchase controls.
                item.Id=SlotText(n,row.transform,-153,5,104,44,17,TextAlignmentOptions.MidlineRight);
                item.Id.enableWordWrapping=true;
                item.Id.text=CropLabel(entry.Crop);
                if(!FarmSpecies.Hydro(entry.Slot)){
                    item.Grade=SlotText(n,row.transform,639,3,116,58,16);
                    item.Grade.enableWordWrapping=true;
                    item.Grade.color=new Color(1,.84f,.51f,1);
                    item.Extra=NewButton(n,row.transform,-153,51,104,39,entry.Gold?Ui.Remove:"G-02",()=>ClickNative(item,false,true));
                }
            }
            if(n.Lines.Count==1)Info("Native ProduceView size="+row.transform.Cast<RectTransform>().rect+
                " start="+row._startButton.transform.Cast<RectTransform>().anchoredPosition);
        }
        if(n.Checks==1||n.Checks==10||n.Checks==25)
            Info($"Native production rows={n.Lines.Count}/{n.Offers.Count} views={views.Length} stage={frame._currentStageContainer.rect} panel={panel.transform.Cast<RectTransform>().rect} max={frame._maxHeight}");
        if(n.Lines.Count==0){
            if(n.Checks>40)throw new InvalidOperationException("Native menu returned no recipes");
            return;
        }
        var r=frame._currentStageContainer;
        LayoutRebuilder.ForceRebuildLayoutImmediate(r);
        frame._contentLayout.preferredHeight=frame._maxHeight;
        n.Ready=n.Canvas.interactable=n.Canvas.blocksRaycasts=n.Lines.Count==n.Offers.Count;
        if(n.Checks>25&&!n.Ready)throw new InvalidOperationException("Native menu missing recipes");
    }
    private void RevealBed(NativeList n){
        // Only when arriving from a box. Leave manual scroll, search and
        // favorite sorting untouched after that first layout has settled.
        var scroll=n.Panel.GetComponentInParent<ScrollRect>();
        if(scroll==null||scroll.content==null)return;
        var window=scroll.viewport??scroll.transform.Cast<RectTransform>();
        var content=scroll.content;
        float height=window.rect.height,overflow=content.rect.height-height;
        if(height<=0||overflow<=0)return;
        float target=float.MaxValue;
        foreach(var l in n.Lines.Values){
            if(!l.Row.gameObject.activeInHierarchy||
               (revealRecipe!=null?l.Offer.Recipe!=revealRecipe:l.Offer.Slot!=focused))continue;
            var r=l.Row.transform.Cast<RectTransform>();
            float y=content.InverseTransformPoint(r.TransformPoint(r.rect.center)).y;
            target=Mathf.Min(target,content.rect.yMax-y);
        }
        if(target==float.MaxValue)return;
        scroll.StopMovement();
        scroll.verticalNormalizedPosition=1-Mathf.Clamp01((target-height*.5f)/overflow);
        Info($"Overview scrolled to {BedNames[focused]} y={target:0} viewport={height:0} travel={overflow:0}");
    }
    private void ClickNative(NativeLine line,bool take,bool extra){
        var o=line.Offer;
        if(!BoardOpen||menu==null||!menu.Ready||!menu.Lines.TryGetValue(line.Row.Pointer,out var live)||live!=line||BoardBusy||state==null||buildPage||!MatchesSlot(menu.Owner,menu.Started,o)||line.Row.Scheme?._id!=o.Recipe)return;
        Info($"Native action {o.Recipe} take={take} extra={extra}");
        if(o.Bench){BenchAction(o.Crop,take);return;}
        var b=state.beds[o.Slot];
        if(!Unlocked(o.Slot) || b.crop>=0 && b.crop!=o.Crop || b.batch>0 && b.recipe!=o.Recipe)return;
        if(b.batch==0){
            if(!PlantOptions.Plans.TryGetValue((o.Slot,o.Crop,b.next),out var plan) ||
               o.Recipe!=(o.Gold?plan.Gold:plan.Recipe))return;
            if(extra){
                if(plan.Gold==null || !o.Gold && state.goldStock<1)return;
                goldPreview=o.Gold?null:plan.Gold;
                revealRecipe=goldPreview??plan.Recipe;
                askSeed=null;focused=o.Slot;tipUntil=0;nextUiUpdate=0;
                Info("G-02 preview "+(goldPreview??"off")+" in "+BedNames[o.Slot]);
                return;
            }
        }
        if(extra){
            if(!b.ready&&!MayTend(b))return;
        }else if(take!=b.ready||!take&&b.batch>0)return;
        selection[o.Slot]=o.Crop;
        BoardAction(o.Slot,extra&&b.ready,o.Gold&&b.batch==0);
    }
    private bool MayTend(View b)=>b.batch>0&&!b.ready&&!b.tended&&b.elapsed*2>=b.total&&state.power;
    private static void FitButton(DefaultUIButton b){
        if(Ui.Language!="ch")
            foreach(var label in b.GetComponentsInChildren<TextMeshProUGUI>(true))Ui.Fit(label);
    }
    private static void SetCaption(DefaultUIButton b,string text){
        if(b._text!=text){b.SetRawText(text,18);FitButton(b);}
    }
    private static void EnableButton(DefaultUIButton b,bool active,bool usable){
        if(b==null)return;
        if(b.gameObject.activeSelf!=active)b.gameObject.SetActive(active);
        if(active&&b.Interactable!=usable)b.Interactable=usable;
    }
    private static void DrawActions(NativeLine line,bool planted,bool ready,bool start,bool busy){
        var row=line.Row;
        var o=line.Offer;
        if(planted && row._getItemsButton._button.OnClickField?.Pointer!=line.Take.Pointer){
            Info("Rebound ready button "+o.Recipe);
            row._getItemsButton._button.OnClickField=line.Take;
        }
        if((start||o.PreviewOnly) && row._startButton._button.OnClickField?.Pointer!=line.Start.Pointer)
            row._startButton._button.OnClickField=line.Start;
        EnableButton(row._cancelButton,false,false);EnableButton(row._restartButton,false,false);
        EnableButton(row._getItemsButton,ready,!busy);
        EnableButton(row._startButton,!planted,start);
    }
    private void DrawNative(NativeList n){
        bool busy=BoardBusy;
        var note=Time.unscaledTime<tipUntil?notice:
            goldPreview!=null?(state.goldStock==0?Ui.GoldMissing:Ui.GoldPreview):
            !Layout.Physical?Layout.Note:
            !state.power?Ui.PowerOff:
            benchPage?Ui.BenchInfo:
            bedside!=null?Ui.Current(BedNames[focused]):
            tier<3?Ui.UnlockHydro:!state.hydro?Ui.HydroNeed:"";
        if(n.Note.text!=note)n.Note.text=note;
        EnableButton(n.Fields,true,benchPage&&!busy);
        var tab=benchPage?n.Bench:n.Fields;
        if(n.TabCaption.text!=tab._text){
            n.ActiveTab.rectTransform.anchoredPosition=new Vector2(benchPage?448:318,-4);
            n.ActiveTab.rectTransform.sizeDelta=new Vector2(benchPage?135:119,36);
            n.TabCaption.rectTransform.sizeDelta=new Vector2(benchPage?127:111,36);
            Caption(n.TabCaption,tab._text,0xf2f1e4);
        }
        DrawSlots(n,busy);
        string hover=null;
        SetCaption(n.Level,state.build.next==0?Ui.Details:state.build.finish>0?Ui.InProgress:Ui.NextLevel);
        EnableButton(n.Level,true,bedside==null&&!busy);
        EnableButton(n.Bench,true,tier==3&&!busy&&!benchPage);
        DressPlantPanel(n.Frame._areaPanel);
        bool occupied=state.bench?.Any(x=>x.started>0)==true;
        foreach(var line in n.Lines.Values){
            var o=line.Offer;var row=line.Row;
            if(row==null)continue;
            if(o.PreviewOnly){
                DrawActions(line,false,false,false,busy);
                continue;
            }
            var b=o.Bench?null:state.beds[o.Slot];
            var sample=o.Bench?state.bench[o.Crop]:null;
            // SPT can finish slightly before the client's countdown on reload.
            // Wait for the native storage as well before exposing either payout.
            bool ready=(o.Bench?sample.ready:b.ready) && garden.CompleteItemsStorage?.GetItemsCount(o.Recipe)>0;
            bool planted=o.Bench?sample.started>0:b.batch>0;
            bool start=!planted&&!busy&&state.power&&(o.Bench?!occupied&&sample.have>0:
                supplies!=null&&(!o.Gold||state.goldStock>0)&&(b.next>1||supplies[o.Crop]>0)&&supplies[WaterStock]>0&&
                (FarmSpecies.Hydro(o.Slot)?state.hydro&&supplies[NutrientStock]>0:supplies[SoilStock]>0));
            DrawActions(line,planted,ready,start,busy);
            if(line.Extra!=null){
                bool confirm=askSeed!=null && askSeed.Seen==b && askSeed.Crop==o.Crop;
                bool option=!planted && !FarmSpecies.Hydro(o.Slot) && (o.Gold||state.goldStock>0);
                bool show=option||planted&&row.gameObject.activeInHierarchy&&(ready||MayTend(b));
                EnableButton(line.Extra,show,!busy);
                // The cloned EFT button highlights correctly but its inherited tooltip can be masked by the list.
                if(option&&!busy&&line.Extra.isActiveAndEnabled&&line.Extra._button.IsPointerOver)
                    hover=o.Gold?Ui.GoldRemoveHint:Ui.GoldHint;
                if(show)SetCaption(line.Extra,option?(o.Gold?Ui.Remove:"G-02"):ready?(confirm?Ui.Confirm:Ui.Save(o.Crop)):Ui.Tend);
                if(line.Grade!=null){
                    string grade=o.Gold?Ui.GoldGrade:"";
                    if(line.Grade.text!=grade)line.Grade.text=grade;
                }
            }
        }
        if(n.Footer!=null){
            string footer=benchPage?"":hover??SlotCaption(ReadSlot(n.Owner));
            if(n.Footer.text!=footer)n.Footer.text=footer;
        }
    }
    private void CloseNative(){
        var n=menu;menu=null;
        if(n==null)return;
        ReleasePurchases(n);
        n.RestoreOverview?.Invoke();n.RestoreOverview=null;
        if(n.Cells!=null)foreach(var c in n.Cells)if(c?.Button!=null)c.Button.onClick.RemoveListener(c.Click);
        if(n.Canvas!=null)n.Canvas.interactable=false;
        if(n.Frame!=null){
            var block=n.Frame.GetComponent<CanvasGroup>()??n.Frame.gameObject.AddComponent<CanvasGroup>();
            block.interactable=false;block.blocksRaycasts=false;block.alpha=0;
        }
        retired.Add(n);RetirePanels();
    }
    private void RetirePanels(bool disposing=false){
        for(int i=retired.Count-1;i>=0;--i){
            var n=retired[i];
            if(!disposing&&n.Frame!=null&&n.Opening!=null&&!n.Opening.IsCompleted)continue;
            retired.RemoveAt(i);
            if(n.Frame==null)continue;
            try{
                if(n.Site!=null)CloseConstruction(n.Site);
                if(n.Panel!=null&&n.Opening!=null)n.Panel.Close();
                n.Frame.Close();
            }catch(Exception e){Info("Native menu close: "+e.GetBaseException().Message);}
            finally{
                if(n.Frame!=null){n.Frame.gameObject.SetActive(false);Obj.Destroy(n.Frame.gameObject);}
            }
        }
    }
}
