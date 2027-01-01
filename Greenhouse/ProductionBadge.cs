using EFT.Hideout;
using UnityEngine;

namespace GreenhouseLab;

internal sealed partial class Room {
    // Only presentation. Take the next completion from the existing server
    // snapshot, not the selected plot or the Gym's (possibly shared) queue.
    private enum BadgeState { Idle, Paused, Working, Ready }
    private readonly record struct ProductionBadge(BadgeState State,float Fill){
        internal bool HasOrder=>State!=BadgeState.Idle;
        internal bool Ready=>State==BadgeState.Ready;
        internal static ProductionBadge Read(Snapshot snapshot){
            bool occupied=false;
            int left=int.MaxValue;
            float fill=0;
            void Consider(int elapsed,int total){
                if(!snapshot.power||total<=0||total-elapsed>=left)return;
                left=total-elapsed;
                // Only ready=true may advertise completion. No extrapolation
                // through power loss or a delayed acknowledgement.
                fill=Math.Clamp((float)elapsed/total,0f,.99f);
            }
            foreach(var bed in snapshot.beds){
                if(bed.batch<=0)continue;
                occupied=true;
                if(bed.ready)return new(BadgeState.Ready,0);
                Consider(bed.elapsed,bed.total);
            }
            foreach(var lot in snapshot.bench){
                if(lot.started<=0)continue;
                occupied=true;
                if(lot.ready)return new(BadgeState.Ready,0);
                if(!lot.interrupted)Consider(lot.elapsed,lot.total);
            }
            if(left<int.MaxValue)return new(BadgeState.Working,fill);
            return occupied?new(BadgeState.Paused,0):default;
        }
    }
    private ProductionBadge plantBadge;

    // No new producer, timer or sprite. The clone already has EFT's filled
    // image. Leave the static header free for construction progress.
    private void DrawPlantProduction(AreaIcon icon,bool shortcut){
        var face=plantBadge.Ready?icon._readyToPerformSprite:icon._defaultSprite;
        var bg=icon.BackgroundImage;
        if(bg!=null&&face!=null&&bg.sprite!=face)bg.sprite=face;
        if(!shortcut)return;
        // A new order has zero fill until the next snapshot. The native
        // producing symbol gives immediate feedback without faking progress.
        var gear=icon._producingIcon;
        bool working=plantBadge.State==BadgeState.Working;
        if(gear!=null&&gear.activeSelf!=working)gear.SetActive(working);
        var progress=icon._producingProgressState;
        var image=icon._producingImage;
        if(progress==null||image==null||image==bg||image.gameObject!=progress)return;
        bool show=plantBadge.Fill>0;
        if(show){
            if(image.fillAmount!=plantBadge.Fill)image.fillAmount=plantBadge.Fill;
            var color=image.color;
            if(color.a!=1f){color.a=1f;image.color=color;}
        }
        if(progress.activeSelf!=show)progress.SetActive(show);
    }

    // EFT tweens fillAmount and can reactivate both children after a harvest.
    // Mask only their common parent, leaving the native tweens, listeners,
    // upgrade track, hover and interaction untouched. Restore it on rebind.
    private struct GymProgressMask {
        private AreaIcon owner;
        private GameObject container;
        private bool restore;

        internal void Release(){
            if(restore&&container!=null&&!container.activeSelf)container.SetActive(true);
            owner=null;container=null;restore=false;
        }
        internal bool Bind(AreaIcon icon){
            if(icon==null){Release();return false;}
            if(icon!=owner||container==null){
                Release();
                var progress=icon._producingProgressState;
                var ready=icon._producingReadyState;
                if(progress==null||ready==null)return false;
                var parent=progress.transform.parent;
                if(parent==null||parent.parent!=icon.transform||ready.transform.parent!=parent||
                   parent.childCount!=2||parent.name!="ProducingImageContainer")return false;
                owner=icon;container=parent.gameObject;
            }
            if(container.activeSelf){restore=true;container.SetActive(false);}
            return true;
        }
    }
    private GymProgressMask gymMapMask,gymBarMask,gymDetailsMask;
    private bool soleGymProducer;
    private void ReleaseGymMasks(){
        gymMapMask.Release();gymBarMask.Release();gymDetailsMask.Release();
    }

    private void ApplyGymMask(AreaPanel panel,ref GymProgressMask mask){
        var icon=panel!=null&&panel.Data?.Template?.Type==EFT.EAreaType.Gym?panel.AreaIconCreated:null;
        if(icon!=null&&icon.Data!=null&&icon.Data.Template?.Type!=EFT.EAreaType.Gym)icon=null;
        if(!mask.Bind(icon))return;
        var gear=icon._producingIcon;
        if(gear!=null&&gear.activeSelf)gear.SetActive(false);
        if(!plantBadge.HasOrder)return;
        var bg=icon.BackgroundImage;
        if(bg!=null&&bg.sprite==icon._readyToPerformSprite&&icon._defaultSprite!=null)
            bg.sprite=icon._defaultSprite;
        if(panel._statusObject!=null&&panel._statusObject.activeSelf)panel._statusObject.SetActive(false);
    }
}
