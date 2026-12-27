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
    private static Harmony patch;
    private static bool warned;

    private static HashSet<string> BuildRecipes(){
        var ids=new HashSet<string>(StringComparer.Ordinal);
        // Match the fixed bed IDs from Greenhouse-Server/Beds.cs, including
        // the legacy tomato bed's three IDs. Never claim an entire ID prefix.
        for(int slot=0;slot<4;++slot){
            for(int crop=0;crop<=6;++crop){
                for(int batch=1;batch<=(crop==0?3:1);++batch)
                {
                    ids.Add($"67670000000000000009{slot}{crop:D2}{batch}");
                    ids.Add(slot==0&&crop==0?$"67670000000000000000008{batch}"
                                            :$"67670000000000000008{slot}{crop:D2}{batch}");
                }
            }
        }
        ids.Add("676700000000000000084071");
        ids.Add("676700000000000000085081");
        ids.Add("676700000000000000085082");
        // Propagation bench only. 401, 402 and 410 belong to nutrition.
        foreach(int index in new[]{403,404,405,406,407,408,409,411,412})
            ids.Add($"676900000000000000000{index}");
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
