using EFT.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Obj=UnityEngine.Object;

namespace GreenhouseLab;

internal sealed partial class Room {
    // One immutable mapping per menu. A delayed event must never resolve an
    // old list index against a newly unlocked or newly occupied bed.
    private sealed class PlotDropdown {
        internal int Mask;
        internal int[] Slots;
        internal DropDownBox Box;
        internal RectTransform Popup;
        internal Il2CppSystem.Action<int> Changed;
        internal Il2CppSystem.Action Unsubscribe;
        internal RectTransform Cover;
        internal UnityAction Outside;
        internal DefaultUIButton[] Options;
        internal bool Fallback;
    }

    private int PlotMask(){
        int mask=0;
        if(state?.beds is {Length:>=4})
            for(int i=0;i<4;i++)if(FreeSoil(i))mask|=1<<i;
        return mask;
    }

    private static string PlotCaption(int slot)=>slot<0?Ui.Full:Ui.Plot(BedNames[slot]);

    private bool SetupPlots(NativeList n,Transform toolbar){
        if(benchPage||buildPage||n.Site!=null)return false;
        int mask=PlotMask();
        var p=n.Plots=new PlotDropdown{Mask=mask,Slots=Enumerable.Range(0,4).Where(i=>(mask&(1<<i))!=0).ToArray()};
        if(p.Slots.Length>0){
            try{
                // Borrow only the appearance of the inactive control. No calls on
                // the flea window, no shared options, handlers or open panel.
                var filter=ItemUiContext.Instance?._ragfairFilterWindow;
                var source=filter?._displayOwnerDropdown;
                if(source!=null&&!source.gameObject.activeInHierarchy&&!source.CurrentState&&
                   source._openPanel!=null&&source._openPanel.IsChildOf(source.transform)){
                    var box=p.Box=Obj.Instantiate(source,toolbar,false);
                    box.name="Greenhouse · Soil plots";
                    if(box._openPanel==null||!box._openPanel.IsChildOf(box.transform)||
                       box._button==null||!box._button.transform.IsChildOf(box.transform)||
                       box._elementsContainer==null||!box._elementsContainer.IsChildOf(box._openPanel)||
                       box._currentValueText==null||!box._currentValueText.transform.IsChildOf(box.transform)||
                       (box._values!=null&&box._values.Pointer==source._values?.Pointer)||
                       (box._onValueChanged!=null&&box._onValueChanged.Pointer==source._onValueChanged?.Pointer)||
                       (box._onDropdownClosed!=null&&box._onDropdownClosed.Pointer==source._onDropdownClosed?.Pointer))
                        throw new InvalidOperationException("Shared dropdown content");
                    var clicks=box._button.onClick;
                    for(int i=0;i<clicks.GetPersistentEventCount();i++)
                        if(clicks.GetPersistentTarget(i)!=box)throw new InvalidOperationException("External dropdown handler");
                    p.Popup=box._openPanel;
                    // Keep the right edge fixed while clearing the longer English heading.
                    int inset=Ui.Language=="en"?12:0;
                    Place(box.transform.Cast<RectTransform>(),296+inset,2,145-inset,40);
                    box.gameObject.SetActive(true);
                    var labels=new Il2CppSystem.Collections.Generic.List<string>();
                    foreach(int slot in p.Slots)labels.Add(PlotCaption(slot));
                    box.Show(labels.Cast<Il2CppSystem.Collections.Generic.IEnumerable<string>>(),(Il2CppSystem.Func<int,bool>)null);
                    if(box._values==null||box._values.Count!=p.Slots.Length)
                        throw new InvalidOperationException("Dropdown option count");
                    box.UpdateValue(Math.Max(0,Array.IndexOf(p.Slots,vacant)),false,playSound:false);
                    Ui.Fit(box._currentValueText);
                    box.Interactable=false;
                    p.Changed=(System.Action<int>)(index=>{
                        if(p.Box==box&&!p.Fallback)ChoosePlot(n,p,index);
                    });
                    p.Unsubscribe=box.OnValueChanged.Subscribe(p.Changed);
                    return true;
                }
            }catch(Exception e){Info("Soil dropdown unavailable: "+e.GetBaseException().Message);}
        }
        PlotButtons(n,p);
        return false;
    }

    private void ChoosePlot(NativeList n,PlotDropdown p,int index){
        if(menu!=n||n.Plots!=p||!BoardOpen||!n.Ready||BoardBusy||benchPage||buildPage)return;
        if(p.Cover!=null)p.Cover.gameObject.SetActive(false);
        nextUiUpdate=0;
        if((uint)index>=(uint)p.Slots.Length||PlotMask()!=p.Mask)return;
        int slot=p.Slots[index];
        if(!FreeSoil(slot))return;
        goldPreview=null;revealRecipe=null;askSeed=null;confirm=null;tipUntil=0;
        // Old recipe rows are invalid as soon as a different slot is chosen.
        // RefreshNative will bind the new slot before accepting any actions.
        if(slot!=vacant)n.Ready=false;
        focused=highlighted=slot;
        ShowBedView();
    }

    private void DrawPlots(NativeList n,bool busy){
        var p=n.Plots;
        if(p==null||benchPage||buildPage)return;
        if(p.Mask!=PlotMask()){
            ClosePlots(n);
            SetupPlots(n,n.Frame._areaPanel.transform);
            p=n.Plots;
        }
        bool usable=!busy&&n.Ready&&p.Slots.Length>1;
        if(!p.Fallback){
            try{
                if(p.Box==null)throw new InvalidOperationException("Missing dropdown");
                if(!usable&&p.Box.CurrentState)p.Box.ToggleMenu(false);
                int index=Array.IndexOf(p.Slots,vacant);
                if(index>=0&&p.Box.CurrentIndex!=index)p.Box.UpdateValue(index,false,playSound:false);
                if(p.Box.Interactable!=usable)p.Box.Interactable=usable;
                EnableButton(n.Fields,false,false);
                return;
            }catch(Exception e){
                Info("Soil dropdown fallback: "+e.GetBaseException().Message);
                PlotButtons(n,p);
            }
        }
        if(!usable&&p.Cover!=null)p.Cover.gameObject.SetActive(false);
        SetCaption(n.Fields,PlotCaption(vacant)+(usable?"  ▾":""));
        EnableButton(n.Fields,true,usable);
    }

    // An independent list of native buttons for UI variants lacking the
    // original combobox. The click catcher only exists inside this page.
    private void PlotButtons(NativeList n,PlotDropdown p){
        ReleasePlotBox(p);
        p.Fallback=true;
        Wire(n,n.Fields,()=>{
            if(n.Plots!=p||benchPage||buildPage||p.Slots.Length<2||p.Mask!=PlotMask())return;
            if(p.Cover==null){
                var go=new GameObject("Greenhouse · Soil plot selector");
                go.layer=n.Fields.gameObject.layer;
                var cover=p.Cover=go.AddComponent<RectTransform>();
                cover.SetParent(n.Frame.transform,false);
                cover.anchorMin=Vector2.zero;cover.anchorMax=Vector2.one;
                var span=screen.transform.Cast<RectTransform>().rect.size;
                cover.offsetMin=-span;cover.offsetMax=span;
                var shield=go.AddComponent<Image>();
                shield.color=Color.clear;shield.raycastTarget=true;
                var close=go.AddComponent<Button>();
                close.targetGraphic=shield;close.transition=Selectable.Transition.None;
                p.Outside=(System.Action)(()=>{if(n.Plots==p&&p.Cover!=null)p.Cover.gameObject.SetActive(false);});
                close.onClick.AddListener(p.Outside);
                p.Options=new DefaultUIButton[p.Slots.Length];
                for(int i=0;i<p.Slots.Length;++i){
                    int index=i;
                    p.Options[i]=NewButton(n,cover,0,0,145,40,PlotCaption(p.Slots[i]),()=>ChoosePlot(n,p,index));
                }
            }
            p.Cover.SetAsLastSibling();
            p.Cover.gameObject.SetActive(true);
            for(int i=0;i<p.Options.Length;i++)
                p.Options[i].transform.position=n.Fields.transform.TransformPoint(0,-42*(i+1),0);
        });
    }

    private bool DismissPlots(){
        var n=menu;var p=n?.Plots;
        if(p==null)return false;
        if(p.Cover!=null&&p.Cover.gameObject.activeSelf){p.Cover.gameObject.SetActive(false);return true;}
        try{
            if(p.Box==null||!p.Box.CurrentState)return false;
            p.Box.ToggleMenu(false);
        }catch(Exception){PlotButtons(n,p);nextUiUpdate=0;}
        return true;
    }

    private static void ReleasePlotBox(PlotDropdown p){
        var box=p.Box;p.Box=null;
        try{p.Unsubscribe?.Invoke();}catch(Exception){}
        p.Unsubscribe=null;p.Changed=null;
        var popup=p.Popup;p.Popup=null;
        if(box!=null&&popup!=null){
            try{if(box.CurrentState)box.ToggleMenu(false);box.Close();}catch(Exception){}
        }
        // EFT may have moved this clone to the global popup layer.
        if(popup!=null&&(box==null||!popup.IsChildOf(box.transform))){
            popup.gameObject.SetActive(false);Obj.Destroy(popup.gameObject);
        }
        if(box!=null){box.gameObject.SetActive(false);Obj.Destroy(box.gameObject);}
    }

    private void ClosePlots(NativeList n){
        var p=n?.Plots;
        if(p==null)return;
        n.Plots=null;
        ReleasePlotBox(p);
        if(p.Cover!=null){p.Cover.gameObject.SetActive(false);Obj.Destroy(p.Cover.gameObject);}
    }
}
