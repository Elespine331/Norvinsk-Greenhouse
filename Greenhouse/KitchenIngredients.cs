using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using HarmonyLib;
using Stash=Il2CppSystem.Collections.Generic.IEnumerable<EFT.InventoryLogic.Item>;

namespace GreenhouseLab;

// Keep native handover, inventory filtering and counters. Only the ingredient
// on a greenhouse dish may switch templates. No stash item is edited.
internal static class KitchenIngredients {
    private const string Prefix="676900000000000000000";
    private static readonly HashSet<string> Dishes=new(StringComparer.Ordinal){
        Prefix+"201",Prefix+"202",Prefix+"203",Prefix+"204",Prefix+"205",Prefix+"206",
        Prefix+"207",Prefix+"304",Prefix+"306"
    };
    private static readonly HashSet<string> Legacy=new(StringComparer.Ordinal){Prefix+"302",Prefix+"303"};
    private static readonly Dictionary<string,(string Common,string Choice)> Grades=BuildGrades();
    private static bool warned;

    private static Dictionary<string,(string,string)> BuildGrades(){
        var result=new Dictionary<string,(string,string)>(StringComparer.Ordinal);
        for(int crop=0;crop<9;crop++){
            string stem=crop==0?"67670000000000000000007":"6768000000000000000000"+crop;
            string common=stem+"2",choice=stem+"3";
            result[common]=result[choice]=(common,choice);
        }
        return result;
    }

    internal static void Install(){
        var harmony=new Harmony(Plugin.Id+".kitchen");
        var slot=typeof(HideoutProductionRequirementView);
        try{
            harmony.Patch(AccessTools.DeclaredMethod(slot,nameof(HideoutProductionRequirementView.Show)),
                prefix:new HarmonyMethod(typeof(KitchenIngredients),nameof(Bind)));
            harmony.Patch(AccessTools.DeclaredMethod(slot,nameof(HideoutProductionRequirementView.Refresh)),
                prefix:new HarmonyMethod(typeof(KitchenIngredients),nameof(Refresh)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ProductionPanel),nameof(ProductionPanel.ItemChangedHandler)),
                postfix:new HarmonyMethod(typeof(KitchenIngredients),nameof(StockChanged)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ProduceView),nameof(ProduceView.UpdateView)),
                postfix:new HarmonyMethod(typeof(KitchenIngredients),nameof(HideCollected)));
        }catch(Exception e){Warn(e);}
    }

    private static void Warn(Exception e){
        if(warned)return;
        warned=true;
        Plugin.Journal.LogWarning("Nutrition Unit ingredients: "+e.GetBaseException().Message);
    }

    private static bool Pending(ItemsProducerBase producer,string id)=>
        producer.ProducingItems?.ContainsKey(id)==true||producer.CompleteItemsStorage?.GetItemsCount(id)>0;

    internal static HashSet<string> RetiredWithoutOrder(AreaData area){
        var hideout=UnityEngine.Object.FindObjectOfType<TarkovApplication>()?._hideout;
        var producers=hideout?.ProductionController?.GetAreaProducers(area);
        // If the producer isn't ready, leave the original list intact so an
        // existing job can always be collected. The server blocks new starts.
        if(producers==null||producers.Count==0)return new();
        var hidden=new HashSet<string>(Legacy);
        foreach(var producer in producers)
            if(producer!=null)hidden.RemoveWhere(id=>Pending(producer,id));
        return hidden;
    }

    private static void HideCollected(ProduceView __instance){
        try{
            var scheme=__instance.Scheme;
            if(scheme?.areaType==(int)EAreaType.Kitchen&&Legacy.Contains(scheme._id)&&
               __instance.Producer is {} producer&&!Pending(producer,scheme._id))
                __instance.gameObject.SetActive(false);
        }catch(Exception e){Warn(e);}
    }

    // Native refreshes are keyed by exact template ID. Invalidate the slot
    // even when the last ordinary portion disappears or more comes in.
    private static void StockChanged(ProductionPanel __instance,Item __0){
        try{
            if(__instance.AreaData?.Template?.Type!=EAreaType.Kitchen||__0==null||
               !Grades.TryGetValue(__0.StringTemplateId,out var pair))return;
            __instance._changedTemplateIds?.Add(pair.Common);
            __instance._changedTemplateIds?.Add(pair.Choice);
        }catch(Exception e){Warn(e);}
    }

    private static void Bind(ItemRequirement __2,BaseHideoutScheme __3,Stash __4){
        try{
            if(__3?.areaType==(int)EAreaType.Kitchen&&Dishes.Contains(__3._id)&&
               __2!=null&&Grades.TryGetValue(__2.TemplateId,out var pair))
                Choose(__2,pair,__4);
        }catch(Exception e){Warn(e);}
    }

    private static void Refresh(HideoutProductionRequirementView __instance,Stash __0){
        try{
            var req=__instance._requirement;
            if(req==null||!Grades.TryGetValue(req.TemplateId,out var pair))return;
            var row=__instance.GetComponentInParent<ProduceView>();
            var scheme=row?.Scheme;
            if(scheme?.areaType!=(int)EAreaType.Kitchen||!Dishes.Contains(scheme._id)||
               !Choose(req,pair,__0))return;
            var icon=__instance._itemViewFactory;
            icon.Close();
            icon.Show(req.Item,row.InventoryController,row.ItemUiContext);
        }catch(Exception e){Warn(e);}
    }

    private static bool Choose(ItemRequirement req,(string Common,string Choice) pair,Stash stash){
        if(stash==null||req.BaseCount!=1)return false;
        bool common=req.TemplateId==pair.Common;
        // Test with the game's own eligibility rules. All of our dish slots
        // consume one portion, so an available common portion always suffices.
        if(common){
            req.Test(stash);
            if(req.Fulfilled)return false;
        }
        var other=new ItemRequirement{
            TemplateId=common?pair.Choice:pair.Common,BaseCount=1,IntCount=1,
            OnlyFunctional=req.OnlyFunctional,IsEncoded=req.IsEncoded,IsSpawnedInSession=req.IsSpawnedInSession
        };
        other.Init(EAreaType.Kitchen,req.SourceAreaLevel);
        other.Test(stash);
        if(!other.Fulfilled){
            if(common)return false;
            req.Test(stash);
            if(req.Fulfilled)return false;
        }
        // Keep the original requirement object and its event subscriptions.
        // When neither grade is present, default back to the ordinary icon.
        req.TemplateId=other.TemplateId;
        req._item=other.Item;
        req.Test(stash);
        return true;
    }
}
