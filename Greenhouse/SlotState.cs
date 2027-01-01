namespace GreenhouseLab;

internal sealed partial class Room {
    // Numeric slot IDs are stable inside a facility, never indexes in the sorted recipe list.
    private readonly record struct SlotId(int Index){
        internal int Level=>Index/2+1;
    }
    private enum LotState { Locked, Empty, Retained, Growing, Paused, Mature }
    private readonly record struct SlotState(SlotId Id,int Crop,int Batch,long Started,int Elapsed,int Total,LotState Status){
        internal bool Running=>Status is LotState.Growing or LotState.Paused;
        internal bool Occupied=>Running||Status==LotState.Mature;
        // This is a display estimate between existing snapshots. Eligibility is always server-driven.
        internal int Left(int age)=>Math.Max(0,Total-Elapsed-(Status==LotState.Growing?Math.Clamp(age,0,10):0));
    }

    private SlotId SelectedSlot=>new(focused);
    private SlotState ReadSlot(SlotId id){
        int i=id.Index;
        if(state==null||(uint)i>=FarmSpecies.Slots||!Unlocked(i))
            return new(id,-1,0,0,0,0,LotState.Locked);
        var b=state.beds[i];
        var status=b.batch==0?(b.next>1?LotState.Retained:LotState.Empty):
            b.ready?LotState.Mature:state.power?LotState.Growing:LotState.Paused;
        return new(id,b.crop,b.batch==0?b.next:b.batch,b.started,b.elapsed,b.total,status);
    }
    private bool MatchesSlot(SlotId owner,long started,Entry entry){
        if(entry.PreviewOnly||owner!=SelectedSlot||entry.Bench!=benchPage)return false;
        if(benchPage)return entry.Slot==-1;
        var slot=ReadSlot(owner);
        if(slot.Status==LotState.Locked||entry.Slot!=owner.Index||slot.Started!=started||
            slot.Crop>=0&&slot.Crop!=entry.Crop)return false;
        if(slot.Occupied)return entry.Recipe==state.beds[owner.Index].recipe;
        return PlantOptions.Plans.TryGetValue((entry.Slot,entry.Crop,slot.Batch),out var plan)&&
            entry.Recipe==(entry.Gold?plan.Gold:plan.Recipe);
    }
}
