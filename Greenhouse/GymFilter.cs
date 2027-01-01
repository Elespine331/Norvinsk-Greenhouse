using EFT;
using EFT.Hideout;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Panels=Il2CppSystem.Collections.Generic.Dictionary<EFT.Hideout.EPanelType,EFT.Hideout.RelatedData>;

namespace GreenhouseLab;

// Filter facility display data before asynchronous row creation. The
// producer, its timers and the stage's original RelatedProduction are shared
// with the greenhouse, even when the overview or the room is unavailable.
internal static class GymFilter {
    private static readonly HashSet<string> Recipes=BuildRecipes();
    internal static int RecipeCount=>Recipes.Count;
    internal static bool ContainsFarm(ItemsProducerBase producer){
        var schemes=producer.Schemes;
        foreach(var id in Recipes)if(!schemes.ContainsKey(id))return false;
        return true;
    }
    private static Harmony patch;
    private static bool warned;

    private static HashSet<string> BuildRecipes(){
        var ids=new HashSet<string>(StringComparer.Ordinal);
        // Match exact IDs only. Never claim a prefix or a nutrition recipe.
        foreach(var plan in PlantOptions.Plans.Values){
            ids.Add(plan.Recipe);
            if(plan.Gold!=null)ids.Add(plan.Gold);
        }
        for(int crop=0;crop<FarmSpecies.Count;crop++)ids.Add(FarmSpecies.BenchId(crop));
        // Handover-only construction requests, never productions.
        for(int level=1;level<=3;level++)ids.Add(HomeOrders.Id(level));
        return ids;
    }

    internal static void Install(){
        if(patch!=null)return;
        try{
            var target=AccessTools.DeclaredMethod(typeof(AreaScreenSubstrate),
                nameof(AreaScreenSubstrate.DataToDisplay),new[]{typeof(Stage),typeof(ELevelType)});
            if(target?.ReturnType!=typeof(Panels))throw new MissingMethodException("AreaScreenSubstrate.DataToDisplay");
            var harmony=new Harmony(Plugin.Id+".gym");
            harmony.Patch(target,postfix:new HarmonyMethod(typeof(GymFilter),nameof(Filter)));
            patch=harmony;
            Plugin.Trace($"Gym filter installed for {Recipes.Count} greenhouse recipe IDs");
        }catch(Exception e){
            Plugin.Journal.LogWarning("Gym filter unavailable: "+e.GetBaseException().Message);
        }
    }

    private static void Filter(AreaScreenSubstrate __instance,Panels __result){
        try{
            const EPanelType key=EPanelType.Production;
            var area=__instance?._dataToShow;
            if(area?.Template?.Type is not (EAreaType.Gym or EAreaType.Kitchen)||
               __result==null||!__result.TryGetValue(key,out var panel))return;
            var production=panel?.TryCast<RelatedProduction>();
            if(production==null||production.Type!=key)return;
            var schemes=production.Data;
            if(schemes==null||schemes.Length==0)return;
            var type=area.Template.Type;
            var excluded=type==EAreaType.Kitchen?KitchenIngredients.RetiredWithoutOrder(area):Recipes;
            if(excluded.Count==0)return;
            var keep=new List<BaseHideoutScheme>(schemes.Length);
            foreach(var s in schemes){
                if(s==null||s.areaType!=(int)type||!excluded.Contains(s._id))keep.Add(s);
            }
            int hidden=schemes.Length-keep.Count;
            if(hidden==0)return;
            // DataToDisplay creates this dictionary per view. Never edit the
            // shared scheme array. Sorting, favorites and search all see the
            // same filtered copy passed to ProductionPanel.Show.
            if(keep.Count==0)__result.Remove(key);
            else __result[key]=new RelatedProduction(key){
                Data=new Il2CppReferenceArray<BaseHideoutScheme>(keep.ToArray())
            };
            Plugin.Trace($"{area.Template.Type} display filtered {hidden} greenhouse recipes, kept {keep.Count}");
        }catch(Exception e){
            if(warned)return;
            warned=true;
            Plugin.Journal.LogWarning("Hideout recipe filter: "+e.GetBaseException().Message);
        }
    }
}
