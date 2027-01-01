// Stand-ins for plain DTOs only. No Unity, SPT services, file IO or patches.
using System.Text.Json;

internal readonly record struct MongoId(string Value) {
    public static implicit operator MongoId(string value)=>new(value);
    public override string ToString()=>Value;
    public bool IsEmpty=>string.IsNullOrEmpty(Value);
}
internal enum HideoutAreas { Gym, Generator, WaterCollector, Kitchen }
internal class Requirement {
    public string Type,TemplateId; public int AreaType,RequiredLevel,Count;
    public bool IsFunctional,IsEncoded,IsSpawnedInSession;
}
internal class HideoutProduction {
    public MongoId Id; public HideoutAreas AreaType; public string EndProduct;
    public List<Requirement> Requirements;
    public int Count,ProductionTime,ProductionLimitCount;
    public bool NeedFuelForAllProductionTime,Continuous,Locked,IsEncoded,IsCodeProduction;
}
internal class BotHideoutArea(HideoutAreas type) {
    public HideoutAreas Type=>type;
    public int Level=3; public bool Active=true;
    public Dictionary<string,object> ExtensionData=new();
    public MongoId? LastRecipe { get; set; }
}
internal class Production {
    public MongoId RecipeId {get;set;}
    public long? StartTimestamp {get;set;}
    public int? Progress {get;set;}
    public int? ProductionTime {get;set;}
    public bool? Interrupted {get;set;}
    public bool? SptIsComplete {get;set;}
    public Dictionary<string,object> ExtensionData {get;set;}=new();
}
internal class HideoutState {
    public List<BotHideoutArea> Areas=Enum.GetValues<HideoutAreas>().Select(a=>new BotHideoutArea(a)).ToList();
    public Dictionary<MongoId,Production> Production=new();
}
internal record Drink(int HpPercent);
internal record Charges(int Value);
internal record Update(int? StackObjectsCount=null,Drink FoodDrink=null,Charges Resource=null);
internal record Item(MongoId Id,MongoId Template,string ParentId="stash",Update Upd=null);
internal class Inventory {
    public MongoId? Stash=(MongoId)"stash"; public List<Item> Items=[];
}
internal class PmcData {
    public int Tier=3;
    public HideoutState Hideout=new();
    public Inventory Inventory=new();
}
internal record Pick(MongoId Id,int Count=1);
internal class HideoutSingleProductionStartRequestData {
    public MongoId RecipeId; public List<Pick> Items=[],Tools=[];
}
internal class LocaleDetails { public string Name,ShortName,Description; }
internal static class UiErrors { public static string Text(MongoId id,string text)=>text; }

internal sealed partial class Room {
    private int focused=-1;
    private string goldPreview=null;
    private bool benchPage;
    private record Construction(int Level);
    private static bool ValidSite(Construction value)=>value.Level is >=0 and <=3;
    private bool Unlocked(int i)=>state.build.Level>=Homestead.Minimum(i);
    internal string[] Menu(PmcData p,bool bench=false,bool stock=true,int slot=0){
        var counts=stock?StashCounts.Read(p):null;
        var raw=JsonSerializer.Serialize(new {
            result="ok",power=TomatoBed.Power(p),hydro=TomatoBed.Hydro(p),
            stock=counts?[..^1],goldStock=counts?[^1]??0,
            beds=Enumerable.Range(0,6).Select(i=>TomatoBed.Snapshot(p,i)),
            bench=Propagation.Snapshot(p,stock),schemes=TomatoBed.Schemes,build=new Construction(p.Tier)
        });
        state=JsonSerializer.Deserialize<Snapshot>(raw);
        if(!ValidSnapshot(state))throw new InvalidDataException(raw);
        benchPage=bench;focused=slot;
        var orders=Offers();
        if(!DisplayGuards(orders))throw new InvalidDataException($"Producer rows, tier={p.Tier} slot={slot} bench={bench}");
        return orders.Select(x=>x.Recipe).ToArray();
    }

    // Compare the visible native list to the real orders. Build the expected first
    // crops from the species table, independently of the server's scheme ordering.
    private bool DisplayGuards(List<Entry> orders){
        var owner=SelectedSlot;
        var lot=ReadSlot(owner);
        var shown=DisplayRows();
        if(!shown.Take(orders.Count).SequenceEqual(orders))return false;
        foreach(var order in orders){
            if(order.PreviewOnly||!MatchesSlot(owner,lot.Started,order)||
               MatchesSlot(owner,lot.Started,order with {PreviewOnly=true}))return false;
        }
        if(benchPage||!lot.Occupied)return shown.Count==orders.Count;
        if(orders.Count!=1||orders[0].Crop!=lot.Crop)return false;
        int slot=owner.Index;
        var expected=Enumerable.Range(0,FarmSpecies.Count).Where(c=>FarmSpecies.Supports(c,slot)).ToHashSet();
        if(!expected.Remove(lot.Crop))return false;
        foreach(var row in shown.Skip(1)){
            if(!row.PreviewOnly||row.Bench||row.Gold||row.Slot!=slot||!expected.Remove(row.Crop)||
               row.Recipe!=FarmSpecies.PlantId(slot,row.Crop,1)||
               MatchesSlot(owner,lot.Started,row)||MatchesSlot(owner,lot.Started,row with {PreviewOnly=false}))return false;
        }
        if(expected.Count!=0)return false;
        var previous=state;
        state=state with {power=false};
        try{
            return DisplayRows().SequenceEqual(shown)&&
                shown.Where(row=>MatchesSlot(owner,lot.Started,row)).SequenceEqual(orders);
        }finally{state=previous;}
    }
    internal bool RoutingGuards(){
        var owner=SelectedSlot;
        var lot=ReadSlot(owner);
        if(lot.Status==LotState.Locked)return Offers().Count==0;
        foreach(var row in Offers()){
            if(!MatchesSlot(owner,lot.Started,row)||MatchesSlot(owner,lot.Started+1,row)||
               MatchesSlot(owner,lot.Started,row with {Slot=(row.Slot+1)%6})||
               MatchesSlot(owner,lot.Started,row with {Recipe=""}))return false;
            int old=focused;
            focused=(old+1)%6;
            bool leaked=MatchesSlot(owner,lot.Started,row);
            focused=old;
            benchPage=true;
            leaked|=MatchesSlot(owner,lot.Started,row);
            benchPage=false;
            if(leaked)return false;
        }
        if(!lot.Running)return true;
        var original=state;
        state=state with {power=false};
        var paused=ReadSlot(owner);
        state=original;
        return paused.Status==LotState.Paused && paused.Left(7)==lot.Left(0) &&
            lot.Left(1)==Math.Max(0,lot.Left(0)-1) && lot.Left(10)==lot.Left(60);
    }
    internal bool RejectWrongRack(){
        var plans=state.schemes.ToArray();
        plans[0]=plans[0] with {slot=5,crop=12};
        if(ValidSnapshot(state with {schemes=plans}))return false;
        plans[0]=plans[1];
        return !ValidSnapshot(state with {schemes=plans});
    }
}
public sealed partial class ProduceRegistration {
    internal static object Catalog()=>new {
        stock=Crops.Select((c,i)=>new { c.Code,c.SeedCost,c.Price,c.Width,c.Height,c.Weight,c.Energy,c.Water,c.ChoiceEnergy,c.ChoiceWater,
            seed=Produce.SeedFor(i),common=Produce.Food(i,false),choice=Produce.Food(i,true),offer=Produce.OfferFor(i) }),
        meals=Dishes.Select(d=>new { d.Id,d.Code,d.Price,d.Width,d.Weight,d.Energy,d.Water }),
    };
    internal static void CheckLabels(){
        if (Crops.Length!=13 || Dishes.Length!=11) throw new Exception("Catalog length");
        for(int i=0;i<Crops.Length;i++){
            var c=Crops[i];
            if(c.Code!="gh_"+FarmSpecies.Code(i))throw new Exception(c.Code);
        }
        foreach(var labels in Crops.SelectMany(c=>new[]{c.SeedLabel,c.Normal,c.Choice}).Concat(Dishes.Select(d=>d.Labels))){
            foreach(var lang in new[]{"ch","en","ru"}){
                var x=labels[lang];
                if(new[]{x.Name,x.ShortName,x.Description}.Any(string.IsNullOrWhiteSpace))throw new Exception(lang);
            }
        }
    }
}
