using EFT.UI;
using EFT.UI.Screens;
using UnityEngine;
using UnityEngine.UI;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Scope the trip to one cloned production panel. No global Ragfair hooks, no
    // navigation commands and no replay of the purchase, planting or handover.
    private sealed class MarketVisit {
        internal nint Session;
        internal float Deadline,NextCheck;
        internal bool Away,SeenMarket;
        internal CanvasGroup Input;
        internal bool WasInteractive,WasBlocking;
        internal string Filter;
        internal float Scroll;
    }
    private void BindPurchase(NativeList n,NativeLine line){
        var button=line.Row?._buyButton;
        if(button==null)return;
        var original=button._onClick;
        if(original==null||original.Pointer==line.Buy?.Pointer)return;
        line.OriginalBuy=original;
        line.Buy=(System.Action<bool>)(flag=>{
            var row=line.Row;
            if(menu!=n||!BoardOpen||!n.Ready||BoardBusy||buildPage||n.Owner!=SelectedSlot||screen?._session==null||
               n.BenchPage!=benchPage||row==null||row.Scheme?._id!=line.Offer.Recipe||
               !n.Lines.TryGetValue(row.Pointer,out var current)||current!=line)return;
            var scroll=n.Panel.GetComponentInParent<ScrollRect>();
            var position=scroll!=null?scroll.verticalNormalizedPosition:1;
            var visit=n.Visit=new MarketVisit{
                Session=screen._session.Pointer,Deadline=Time.unscaledTime+3f,
                Filter=n.Panel._searchInputField?.text,
                Scroll=float.IsFinite(position)?Mathf.Clamp01(position):1
            };
            try{original.Invoke(flag);}
            catch{if(n.Visit==visit)n.Visit=null;throw;}
        });
        button._onClick=line.Buy;
    }
    private static void ReleasePurchases(NativeList n){
        n.Visit=null;
        foreach(var line in n.Lines.Values){
            if(line.Buy==null||line.Row==null)continue;
            var button=line.Row._buyButton;
            if(button!=null&&button._onClick?.Pointer==line.Buy.Pointer)button._onClick=line.OriginalBuy;
            line.OriginalBuy=line.Buy=null;
        }
    }
    private void RequestBoardStock(){
        nextBedUpdate=0;
        if(request!=null&&pending=="info"&&queuedCheck==null&&waiting==null)queuedCheck=(target,"info");
    }
    private bool HoldForMarket(NativeList n,bool available){
        var visit=n.Visit;
        float now=Time.unscaledTime;
        if(visit.Away&&!available&&now<visit.NextCheck)return true;
        var current=EftScreenManager.Instance?.CurrentScreenController?.ScreenType??EEftScreenType.None;
        bool market=current==EEftScreenType.FleaMarket||
            (current==EEftScreenType.Traders||!available&&current is (EEftScreenType.None or EEftScreenType.Hideout))&&
            MenuUI.Instantiated&&MenuUI.Instance.TradingScreen?._ragfairScreen?.isActiveAndEnabled==true;
        bool returning=available&&(current==EEftScreenType.Hideout||
            current==EEftScreenType.None&&visit.SeenMarket);
        bool otherArea=current==EEftScreenType.Hideout&&screen.isActiveAndEnabled&&!screen._areaScreenSuspended&&
            (screen._areaSubstrate?.isActiveAndEnabled==true||screen._customizationPanel?.isActiveAndEnabled==true||
             screen._hideoutRear?._firstPerson==true);
        // A locked market, an ordinary close or an unrelated navigation must never
        // leave a pending auto-open. The screen stack may be empty between screens.
        if(market){
            visit.SeenMarket=true;
            visit.Deadline=now+3f;
        }else if(returning){
            if(visit.Away){
                n.Visit=null;
                if(!visit.SeenMarket||screen._session?.Pointer!=visit.Session){
                    ToggleBoard(false);
                    return false;
                }
                ResumeMarket(n,visit);
            }else if(now>=visit.Deadline)n.Visit=null;
            return false;
        }else if(otherArea||now>=visit.Deadline||current is not (EEftScreenType.None or EEftScreenType.Hideout or EEftScreenType.Traders)){
            n.Visit=null;
            if(visit.Away)ToggleBoard(false);
            return false;
        }else if(available&&!visit.Away)return false;
        if(!visit.Away){
            visit.Away=true;
            screenVisible=false;
            // EFT owns the cover transition. Keep the facility and virtual camera
            // in place so Cinemachine never blends back to the map behind the market.
            if(n.Frame!=null){
                var input=visit.Input=n.Frame.GetComponent<CanvasGroup>()??n.Frame.gameObject.AddComponent<CanvasGroup>();
                visit.WasInteractive=input.interactable;
                visit.WasBlocking=input.blocksRaycasts;
                input.interactable=input.blocksRaycasts=false;
            }
        }
        visit.NextCheck=now+(market ? .15f : 0f);
        return true;
    }
    private void ResumeMarket(NativeList n,MarketVisit visit){
        // BoardFrame restores the rail and redraws this very same owner and page.
        // Keep G-02 preview, but discard transient confirmation clicks and old stock.
        askSeed=null;confirm=null;supplies=null;
        nextUiUpdate=railCheckAt=0;
        RequestBoardStock();
        if(n.Frame==null||n.Panel==null){CloseNative();return;}
        if(visit.Input!=null){
            visit.Input.interactable=visit.WasInteractive;
            visit.Input.blocksRaycasts=visit.WasBlocking;
        }
        home.RecalculatePlayerItems();
        n.Panel.UpdateViews();
        var input=n.Panel._searchInputField;
        if(input!=null&&visit.Filter!=null&&(visit.Filter.Length!=0||input.text!=visit.Filter)){
            if(input.text!=visit.Filter)input.SetTextWithoutNotify(visit.Filter);
            n.Panel.Search(visit.Filter);
        }
        foreach(var line in n.Lines.Values)BindPurchase(n,line);
        var scroll=n.Panel.GetComponentInParent<ScrollRect>();
        if(scroll!=null){
            LayoutRebuilder.ForceRebuildLayoutImmediate(n.Frame._currentStageContainer);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition=visit.Scroll;
        }
        n.Revealed=true;
    }
}
