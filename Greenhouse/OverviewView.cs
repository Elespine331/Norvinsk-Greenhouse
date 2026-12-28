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
    private Texture2D Art(int id){
        if(!deskTextures.TryGetValue(id,out var tex))deskTextures[id]=tex=Insignia(id);
        return tex;
    }
    // Transparent, antialiased hexagonal badge and two shoots. Draw once and
    // share the texture between the marker, the hideout rail and the heading.
    private static Texture2D Insignia(int mode){
        const int n=128;
        var raw=new Color32[n*n];
        static float Leaf(float x,float y)=>Math.Abs(y)/.125f+x*x/.0676f;
        for(int j=0;j<n;j++)for(int i=0;i<n;i++){
            float x=(i-63.5f)/64,y=(j-63.5f)/64,ax=Math.Abs(x);
            int rgb=0xffffff;
            byte alpha=0;
            float a=x-.195f,b=y-.244f,f=x+.166f,g=y-.151f;
            bool blade=Leaf(.766f*a+.643f*b,-.643f*a+.766f*b)<1 || Leaf(.819f*f-.574f*g,.574f*f+.819f*g)<.94f;
            bool stalk=Math.Abs(x-.008f)<.036f&&y>-.197f&&y<.118f;
            bool tray=(ax<.433f&&y>-.239f&&y<-.145f)||(y>-.421f&&y<-.278f&&ax<.385f+(y+.278f)*.37f);
            if(blade||stalk||tray)alpha=255;
            else if(mode!=-3){
                float d=Math.Max(ax,.5f*ax+.8660254f*Math.Abs(y))-.682f;
                if(d>0){rgb=mode==-1?0xadd65e:0xc0c6b4;alpha=(byte)(MathF.Exp(-d*13)*(mode==-1?122:54));}
                else if(d>-.02f){rgb=mode==-1?0xd2f59e:0xbec3b3;alpha=235;}
                else{rgb=mode switch{-1=>0x649826,-2=>0x514734,_=>0x0a0d0b};alpha=245;}
            }
            ref var pixel=ref raw[i+j*n];
            pixel.r=(byte)(rgb>>16);pixel.g=(byte)(rgb>>8);pixel.b=(byte)rgb;pixel.a=alpha;
        }
        var t=new Texture2D(n,n,TextureFormat.RGBA32,true,false,false);
        t.SetPixels32((Il2CppStructArray<Color32>)raw);t.Apply(true,true);return t;
    }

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
    private sealed record Entry(string Recipe,int Slot,int Crop,bool Bench,bool Gold=false,int Units=0);
    private sealed class NativeList {
        internal AreaScreenSubstrate Frame;
        internal ProductionPanel Panel;
        internal Il2CppSystem.Threading.Tasks.Task Opening;
        internal readonly Dictionary<string,Entry> Offers=new();
        internal readonly Dictionary<IntPtr,NativeLine> Lines=new();
        internal readonly List<Il2CppSystem.Action> Actions=new();
        internal Il2CppSystem.Action<AreaData> AreaAction;
        internal Il2CppSystem.Action Close;
        internal DefaultUIButton Fields,Bench,Level;
        internal PlotDropdown Plots;
        internal BuildView Site;
        internal TextMeshProUGUI Note;
        internal CanvasGroup Canvas;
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
        internal Il2CppSystem.Action<string> ForwardStart,ForwardTake;
    }
    private NativeList menu;
    private readonly List<NativeList> retired=new();
    private int vacant=-1;
    private bool FreeSoil(int i)=>i>=0&&i<4&&Unlocked(i)&&state.beds[i].batch==0&&state.beds[i].next==1;
    private List<Entry> Offers(){
        var list=new List<Entry>();
        if(benchPage){
            if(state.bench!=null)foreach(var b in state.bench)list.Add(new(b.recipe,-1,b.crop,true));
            return list;
        }
        if(!FreeSoil(focused))focused=Array.FindIndex(state.beds,b=>FreeSoil(b.slot));
        vacant=focused;
        // An empty plot offers every crop. Never duplicate a recipe for the
        // other empty plots. Occupied beds and retained plants keep their own IDs.
        foreach(var b in state.beds){
            if(!Unlocked(b.slot))continue;
            if(FreeSoil(b.slot)&&b.slot!=vacant)continue;
            int c=b.slot>=4?b.slot+3:b.crop;
            foreach(var plan in state.schemes)
                if(plan.slot==b.slot&&plan.batch==(b.batch>0?b.batch:b.next)&&
                   (FreeSoil(b.slot)||plan.crop==c)){
                    bool gold=b.batch>0?b.gold:goldPreview!=null && goldPreview==plan.goldRecipe;
                    string recipe=b.batch>0?b.recipe:gold?plan.goldRecipe:plan.recipe;
                    list.Add(new(recipe,b.slot,plan.crop,false,gold,plan.units));
                }
        }
        if(goldPreview!=null && !list.Any(x=>x.Recipe==goldPreview))goldPreview=null;
        return list;
    }
    private void RefreshNative(){
        float now=Time.unscaledTime;
        nextUiUpdate=now+.25f;
        if(!BoardOpen||state==null)return;
        bool construction=tier==0||buildPage;
        if(!FindGarden()&&(!construction||home==null))return;
        if(askSeed!=null&&now>=seedUntil)askSeed=null;
        var offers=construction?new List<Entry>():Offers();
        string key=construction?SiteKey(state.build):
            tier+(benchPage?"b":"p")+string.Join("/",offers.Select(o=>o.Recipe));
        key=Ui.Language+key;
        if(menu==null||key!=menu.Key){
            CloseNative();
            if(!construction&&offers.Count==0){BoardNotice(Ui.Recipes);return;}
            var page=menu=new NativeList{Key=key,Site=construction?new BuildView():null};
            foreach(var offer in offers)page.Offers.Add(offer.Recipe,offer);
            ShowNative(page);
        }
        var n=menu;
        if(n.Frame==null)return;
        if(n.Site!=null){DrawConstruction(n);return;}
        if(n.Opening!=null&&!n.Opening.IsCompleted){nextUiUpdate=now+.04f;return;}
        if(n.Opening!=null && (n.Opening.IsFaulted||n.Opening.IsCanceled))
            throw new InvalidOperationException("Production panel: "+n.Opening.Exception?.Message);
        if(!n.Ready){
            BindRows(n);
            if(!n.Ready){nextUiUpdate=now+.08f;return;}
            nextUiUpdate=now+.04f;
        }else if(!n.Revealed){
            n.Revealed=true;
            if(!benchPage&&(bedside!=null||revealRecipe!=null))RevealBed(n);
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
        ShowStaticBadge(frame._areaPanel,PlantSprite(),tier);
        DressPlantPanel(frame._areaPanel);
        var toolbar=frame._areaPanel.transform;
        n.Fields=NewButton(n,toolbar,296,2,145,40,Ui.Plant,()=>SwitchDesk(false));
        n.Bench=NewButton(n,toolbar,448,2,135,40,Ui.Bench,()=>SwitchDesk(true));
        NewButton(n,toolbar,590,2,118,40,Ui.Kitchen,ToKitchen);
        n.Level=NewButton(n,toolbar,715,2,128,40,Ui.Upgrade,OpenConstruction);
        n.Note=Label(n,toolbar,395,43,520,32,16);
        if(n.Site!=null){ShowConstruction(n);return;}
        if(!benchPage&&SetupPlots(n,toolbar))EnableButton(n.Fields,false,false);
        var template=frame._areaSubstrateSettings.Panels[EPanelType.Production].Cast<ProductionPanel>();
        var panel=n.Panel=Obj.Instantiate(template,frame._currentStageContainer,false);
        panel.name="Greenhouse · ProductionPanel";
        panel.gameObject.SetActive(true);
        n.Canvas=panel.gameObject.AddComponent<CanvasGroup>();
        n.Canvas.interactable=false;
        var src=n.Offers.Keys.Select(k=>garden.Schemes[k].Cast<BaseHideoutScheme>()).ToArray();
        var data=new RelatedProduction(EPanelType.Production){Data=new Il2CppReferenceArray<BaseHideoutScheme>(src)};
        home.RecalculatePlayerItems();
        n.Opening=panel.Show(data,area.CurrentStage,ELevelType.Current,area,home._inventoryController,screen._session);
        Info($"Native area opened, page={(benchPage?"bench":"plots")}, recipes={src.Length}, active={panel.gameObject.activeInHierarchy}, header={toolbar.Cast<RectTransform>().rect}");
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
            item.Start=Wire(n,row._startButton,()=>ClickNative(item,false,false));
            item.Take=Wire(n,row._getItemsButton,()=>ClickNative(item,true,false));
            // The view may reinstall its own listener when a live timer finishes.
            // Route both paths through the order guard on this row only.
            item.ForwardStart=(System.Action<string>)(id=>{if(id==entry.Recipe)item.Start.Invoke();});
            item.ForwardTake=(System.Action<string>)(id=>{if(id==entry.Recipe)item.Take.Invoke();});
            row.OnStartProducing=item.ForwardStart;
            row.OnGetProducedItems=item.ForwardTake;
            if(!entry.Bench){
                item.Id=Label(n,row.transform,-99,16,66,32,18);
                item.Id.text=BedNames[entry.Slot];
                item.Id.alignment=TextAlignmentOptions.MidlineLeft;
                // Reserve the native action column for its widest (running timer) state.
                item.Grade=Label(n,row.transform,648,6,104,54,16);
                item.Grade.color=new Color(1,.84f,.51f,1);
                item.Extra=NewButton(n,row.transform,-140,47,112,39,Ui.Save,()=>ClickNative(item,false,true));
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
        frame._contentLayout.preferredHeight=Math.Min(frame._maxHeight,Math.Max(280,r.rect.height+80));
        n.Ready=n.Canvas.interactable=n.Lines.Count==n.Offers.Count;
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
               (revealRecipe!=null?l.Offer.Recipe!=revealRecipe:l.Offer.Slot!=highlighted))continue;
            var r=l.Row.transform.Cast<RectTransform>();
            float y=content.InverseTransformPoint(r.TransformPoint(r.rect.center)).y;
            target=Mathf.Min(target,content.rect.yMax-y);
        }
        if(target==float.MaxValue)return;
        scroll.StopMovement();
        scroll.verticalNormalizedPosition=1-Mathf.Clamp01((target-height*.5f)/overflow);
        Info($"Overview scrolled to {BedNames[highlighted]} y={target:0} viewport={height:0} travel={overflow:0}");
    }
    private void ClickNative(NativeLine line,bool take,bool extra){
        var o=line.Offer;
        if(BoardBusy||state==null||o.Bench!=benchPage||line.Row.Scheme?._id!=o.Recipe)return;
        Info($"Native action {o.Recipe} take={take} extra={extra}");
        if(o.Bench){BenchAction(o.Crop,take);return;}
        var b=state.beds[o.Slot];
        if(!Unlocked(o.Slot)||b.batch>0&&b.recipe!=o.Recipe)return;
        if(extra && b.batch==0){
            if(o.Slot>=4 || (!o.Gold && state.goldStock<1))return;
            var s=state.schemes.Single(x=>x.slot==o.Slot && x.crop==o.Crop && x.batch==b.next);
            if(s.goldRecipe==null)return;
            goldPreview=o.Gold?null:s.goldRecipe;
            revealRecipe=goldPreview??s.recipe;
            askSeed=null;highlighted=o.Slot;tipUntil=0;nextUiUpdate=0;
            Info("G-02 preview "+(goldPreview??"off")+" in "+BedNames[o.Slot]);
            return;
        }
        if(extra){
            if(!b.ready&&!MayTend(b))return;
        }else if(take!=b.ready||!take&&b.batch>0)return;
        selection[o.Slot]=o.Crop;
        BoardAction(o.Slot,extra&&b.ready,o.Gold&&b.batch==0);
        ShowBedView();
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
    private void DrawNative(NativeList n){
        bool busy=BoardBusy;
        var note=Time.unscaledTime<tipUntil?notice:
            goldPreview!=null?(state.goldStock==0?Ui.GoldMissing:Ui.GoldPreview):
            !state.power?Ui.PowerOff:
            benchPage?Ui.BenchInfo:
            bedside!=null?Ui.Current(BedNames[highlighted]):
            tier<3?Ui.UnlockHydro:!state.hydro?Ui.HydroNeed:"";
        if(n.Note.text!=note)n.Note.text=note;
        if(benchPage)EnableButton(n.Fields,true,!busy);
        else DrawPlots(n,busy);
        SetCaption(n.Level,tier==3?Ui.Details:state.build.finish>0?Ui.InProgress:Ui.NextLevel);
        EnableButton(n.Level,true,bedside==null&&!busy);
        EnableButton(n.Bench,true,tier==3&&!busy&&!benchPage);
        DressPlantPanel(n.Frame._areaPanel);
        bool occupied=state.bench?.Any(x=>x.started>0)==true;
        foreach(var line in n.Lines.Values){
            var o=line.Offer;var row=line.Row;
            if(row==null)continue;
            var b=o.Bench?null:state.beds[o.Slot];
            var sample=o.Bench?state.bench[o.Crop]:null;
            // SPT can finish slightly before the client's countdown on reload.
            // Wait for the native storage as well before exposing either payout.
            bool ready=(o.Bench?sample.ready:b.ready) && garden.CompleteItemsStorage?.GetItemsCount(o.Recipe)>0;
            bool planted=o.Bench?sample.started>0:b.batch>0;
            bool start=!planted&&!busy&&state.power&&(o.Bench?!occupied&&sample.have>0:
                supplies!=null&&(!o.Gold||state.goldStock>0)&&(b.next>1||supplies[o.Crop]>0)&&supplies[11]>0&&
                (o.Slot<4?supplies[9]>0:state.hydro&&supplies[10]>0));
            if(planted && row._getItemsButton._button.OnClickField?.Pointer!=line.Take.Pointer){
                Info("Rebound ready button "+o.Recipe);
                row._getItemsButton._button.OnClickField=line.Take;
            }
            if(start && row._startButton._button.OnClickField?.Pointer!=line.Start.Pointer)
                row._startButton._button.OnClickField=line.Start;
            EnableButton(row._cancelButton,false,false);EnableButton(row._restartButton,false,false);
            EnableButton(row._getItemsButton,ready,!busy);
            EnableButton(row._startButton,!planted,start);
            if(line.Id!=null){
                var color=o.Slot==highlighted?new Color(1,.85f,.56f,1):Color.white;
                if(line.Id.color!=color)line.Id.color=color;
            }
            if(line.Extra!=null){
                bool confirm=askSeed?.Seen.slot==o.Slot;
                bool option=!planted && o.Slot<4 && (o.Gold||state.goldStock>0);
                bool show=option||ready||MayTend(b);
                EnableButton(line.Extra,show,!busy);
                if(show)SetCaption(line.Extra,option?(o.Gold?Ui.Remove:"G-02"):ready?(confirm?Ui.Confirm:Ui.Save):Ui.Tend);
                string grade=o.Gold
                    ? (!planted?Ui.GoldGrade:b.tended?"G-02\n"+Ui.Grade(b.choice):"G-02\n"+Ui.Grade(1))
                    : planted && b.tended?Ui.Grade(b.choice):"";
                if(line.Grade.text!=grade)line.Grade.text=grade;
            }
        }
    }
    private void CloseNative(){
        var n=menu;menu=null;
        if(n==null)return;
        ClosePlots(n);
        if(n.Canvas!=null)n.Canvas.interactable=false;
        if(n.Frame!=null){
            var block=n.Frame.GetComponent<CanvasGroup>()??n.Frame.gameObject.AddComponent<CanvasGroup>();
            block.interactable=false;block.blocksRaycasts=false;block.alpha=0;
        }
        retired.Add(n);RetirePanels();
    }
    private void RetirePanels(){
        for(int i=retired.Count-1;i>=0;--i){
            var n=retired[i];
            if(n.Frame!=null&&n.Opening!=null&&!n.Opening.IsCompleted)continue;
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
