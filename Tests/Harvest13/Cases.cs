using System.Text.Json;
using static System.Linq.Enumerable;

static void Check(bool ok,string what="check") {
    if(!ok) throw new InvalidOperationException(what);
}
static HideoutSingleProductionStartRequestData Pay(PmcData p,MongoId id,IEnumerable<string> ids){
    p.Inventory.Items.Clear();
    var req=new HideoutSingleProductionStartRequestData{RecipeId=id};
    foreach(var tpl in ids){
        MongoId n="unit"+p.Inventory.Items.Count;
        p.Inventory.Items.Add(new(n,tpl));
        req.Items.Add(new(n));
    }
    return req;
}

ProduceRegistration.CheckLabels();
var room=new Room();
var empty=new PmcData();
var options=room.Menu(empty);
Check(options.Length==10 && room.RejectWrongRack(),"empty menu");
Check(room.Menu(empty,true).Length==13,"propagation menu");
for(int level=0;level<=3;level++)for(int j=0;j<6;j++){
    var menu=room.Menu(new(){Tier=level},slot:j);
    var expected=PlantOptions.Crops[j].Where(_=>Homestead.Minimum(j)<=level).Select(i=>FarmSpecies.PlantId(j,i,1));
    Check(menu.Order().SequenceEqual(expected.Order()) && room.RoutingGuards(),$"tier {level} slot {j}");
}
Check(PlantOptions.Crops[4].SequenceEqual(new[]{7,12}) && PlantOptions.Crops[5].SequenceEqual(new[]{8}),"hydro");
Check(!FarmSpecies.Supports(8,4) && !FarmSpecies.Supports(7,5) && !FarmSpecies.Supports(12,5));
Check(TomatoBed.Plans.Length==118 && TomatoBed.Plans.Count(x=>x.Gold)==56);
var recipes=new HashSet<string>();
int splits=0,replays=0;
int[] hours=[6,5,7,6,4,5,3,4,5,4,2,6,7], batches=[3,1,1,1,1,1,1,1,2,1,1,3,3];
int[] yieldByCrop=[2,2,1,3,2,2,3,3,2,3,3,2,2], packets=[5,6,6,3,6,3,6,6,5,6,6,5,4];
int[] minutes=[5,60,90,15,60,15,45,60,5,10,30,15,30];
foreach(var plan in TomatoBed.Plans){
    int i=plan.Crop,j=plan.Slot,b=plan.Batch;
    bool gold=plan.Gold;
    string id=plan.Id.ToString();
    Check(recipes.Add(id)&&id.Length==24,id);
    string expected=gold?$"67670000000000000009{j}{i:D2}{b}":
        j==0&&i==0?$"67670000000000000000008{b}":$"67670000000000000008{j}{i:D2}{b}";
    Check(id==expected&&(!gold||j<4)&&b<=batches[i],id);
    Check(plan.Units==yieldByCrop[i]*(gold?2:1)&&plan.Seconds==(b==1?hours[i]:4)*(gold?1800:3600),id);
    var inputs=plan.Inputs().ToList();
    Check(inputs.Contains(Produce.SeedFor(i))==(b==1)&&inputs.Count(x=>x==Produce.Gold)==(gold?1:0));
    Check(inputs.Contains(TomatoBed.Water)&&inputs.Contains(j>=4?Produce.Nutrient:Produce.Medium));
    var f=new PmcData();
    var area=TomatoBed.Area(f);
    if(b>1)area.ExtensionData["gh08Last"+j]=FarmSpecies.PlantId(j,i,b-1);
    var req=Pay(f,id,inputs);
    Check(TomatoBed.CheckInputs(f,req)==null,"plant "+id);
    f.Tier=Homestead.Minimum(j)-1;
    Check(TomatoBed.CheckInputs(f,req)!=null,"locked "+id);
    f.Tier=3;
    var water=f.Inventory.Items.FindIndex(x=>x.Template==TomatoBed.Water);
    f.Inventory.Items[water]=f.Inventory.Items[water] with {Upd=new(FoodDrink:new(59))};
    Check(TomatoBed.CheckInputs(f,req)!=null && StashCounts.Read(f)[15]==0,"partial bottle");
    f.Inventory.Items[water]=f.Inventory.Items[water] with {Upd=null};
    var gen=f.Hideout.Areas.Single(x=>x.Type==HideoutAreas.Generator);
    gen.Active=false; Check(TomatoBed.CheckInputs(f,req)!=null);gen.Active=true;
    if(j>=4){
        var waterStation=f.Hideout.Areas.Single(x=>x.Type==HideoutAreas.WaterCollector);
        waterStation.Level=0; Check(TomatoBed.CheckInputs(f,req)!=null);
        waterStation.Level=1;
    }
    var lot=new Production{RecipeId=id,ProductionTime=plan.Seconds,StartTimestamp=110000,Progress=1};
    f.Hideout.Production[plan.Id]=lot;
    Check(TomatoBed.Lot(f,j)==lot && TomatoBed.CheckInputs(f,req)!=null,"occupied");
    Check(room.Menu(f,false,false,j).SequenceEqual(new[]{id}) && room.RoutingGuards(),"active menu "+id);
    foreach(bool care in new[]{false,true})foreach(bool seeds in new[]{false,true}){
        lot.ExtensionData[TomatoBed.Care]=care;
        lot.ExtensionData[TomatoBed.Seeds]=seeds;
        var cut=plan.Output(care,seeds).ToList();
        int fresh=plan.Units-(seeds?1:0),choice=Math.Min(fresh,(care?1:0)+(gold?1:0));
        Check(cut.Count(x=>x==Produce.Food(i,true))==choice,id);
        Check(cut.Count(x=>x==Produce.Harvested(i))==fresh-choice,id);
        Check(cut.Count(x=>x==Produce.SeedFor(i))==(seeds?packets[i]:0),id);
        if(i==3) Check(plan.Output(care,seeds,true).Count(x=>x==Produce.Food(3,false))==fresh-choice,"legacy potatoes");
        var snap=JsonSerializer.SerializeToElement(TomatoBed.Snapshot(f,j));
        Check(snap.GetProperty(seeds?"savedUnits":"units").GetInt32()==fresh &&
            snap.GetProperty(seeds?"savedChoice":"choice").GetInt32()==choice && snap.GetProperty("packets").GetInt32()==packets[i]);
        splits++;
    }
    lot=JsonSerializer.Deserialize<Production>(JsonSerializer.Serialize(lot));
    f.Hideout.Production[plan.Id]=lot;
    Check(TomatoBed.Flag(lot,TomatoBed.Care)&&TomatoBed.Flag(lot,TomatoBed.Seeds)&&!TomatoBed.Ripe(lot),"json flags");
    lot.Progress=plan.Seconds;
    Check(room.Menu(f,slot:j).SequenceEqual(new[]{id}) && TomatoBed.Ripe(lot) && room.RoutingGuards(),"ready "+id);
    TomatoBed.Commit(area,lot); // SPT hasn't completed a take, e.g. no space.
    Check(!area.ExtensionData.ContainsKey("gh08Picked"+j)&&TomatoBed.Lot(f,j)==lot);
    lot.SptIsComplete=true;
    TomatoBed.Commit(area,lot);
    Check(!TomatoBed.Ripe(lot)&&TomatoBed.Lot(f,j)==null,"replay "+id);
    var retained=TomatoBed.Continuation(f,j);
    if(b<batches[i]){
        Check(retained is {Gold:false} && retained.Crop==i && retained.Batch==b+1);
        Check(room.Menu(f,slot:j).SequenceEqual(new[]{retained.Id.ToString()}) && room.RoutingGuards(),"retained "+id);
        if(j==4)Check(!room.Menu(f,slot:j).Contains(FarmSpecies.PlantId(4,7,1)));
    }else{
        Check(retained==null);
        if(j==4) Check(room.Menu(f,slot:j).Contains(FarmSpecies.PlantId(4,7,1)) && room.Menu(f,slot:j).Contains(FarmSpecies.PlantId(4,12,1)));
    }
    replays++;
}
Console.WriteLine($"Planting: {recipes.Count} recipes. {splits} care/seed split comparisons. {replays} simulated lot round-trips with completion gates.");
// Identical start times and repeated crops must not allow another slot's click.
var simultaneous=new PmcData();
for(int slot=0;slot<FarmSpecies.Slots;slot++){
    int crop=PlantOptions.Crops[slot][0];
    string id=FarmSpecies.PlantId(slot,crop,1);
    simultaneous.Hideout.Production[id]=new Production{
        RecipeId=id,ProductionTime=3600,StartTimestamp=110000,Progress=slot%2==0?1:3600
    };
}
foreach(int slot in new[]{1,0,5,4,3,2,1}){
    string id=FarmSpecies.PlantId(slot,PlantOptions.Crops[slot][0],1);
    Check(room.Menu(simultaneous,slot:slot).SequenceEqual(new[]{id})&&room.RoutingGuards(),"parallel slot "+slot);
}
var first=new PmcData();
TomatoBed.Area(first).LastRecipe="676700000000000000000081";
Check(TomatoBed.Continuation(first,0)?.Id.ToString()=="676700000000000000000082","0.7 succession");
foreach(var plan in Propagation.Plans){
    int i=Array.IndexOf(Propagation.Plans,plan);
    string key=plan.Id.ToString();
    Check(recipes.Add(key)&&plan.Servings==packets[i]&&plan.Minutes==minutes[i]&&plan.Product==Produce.SeedFor(i));
    var f=new PmcData();
    var req=Pay(f,key,plan.Ingredients);
    Check(KitchenGuard.Validate(f,req,plan,out _)==null && StashCounts.PropagationStock(f)[i]==1,"bench "+i);
    if(i==3)Check(KitchenGuard.Validate(f,Pay(f,key,[Produce.Food(3,false)]),plan,out _)!=null);
    Check(KitchenGuard.Validate(f,Pay(f,key,[Produce.Food(i,true)]),plan,out _)!=null);
    f.Hideout.Production[plan.Id]=new(){RecipeId=key,ProductionTime=60,Progress=60,StartTimestamp=1000};
    Check(Propagation.Occupied(f)&&KitchenGuard.Ready(f,plan.Id));
    Check(room.Menu(f,true).Contains(key));
    f.Hideout.Production[plan.Id].SptIsComplete=true;
    Check(!Propagation.Occupied(f)&&!KitchenGuard.Ready(f,plan.Id));
}
int gradeTests=0;
foreach(var plan in KitchenRecipes.Plans){
    var key=plan.Id.ToString();
    Check(recipes.Add(key)&&KitchenRecipes.Get(key)==plan);
    Check(KitchenIngredients.Includes(key)==plan.AcceptsBothGrades);
    if(!plan.AcceptsBothGrades)continue;
    var pairs=plan.Ingredients.Select(x=>KitchenIngredients.Pair(key,x)).ToArray();
    int slots=pairs.Count(p=>p.Choice!=null);
    for(int mask=0;mask<1<<slots;mask++){
        int bit=0;var ingredients=plan.Ingredients.ToArray();var f=new PmcData();
        for(int i=0;i<ingredients.Length;i++){
            var pair=pairs[i];
            if(pair.Choice==null)continue;
            Check(pair.Common==ingredients[i] && KitchenIngredients.Pair(key,pair.Choice)==pair);
            if((mask&(1<<bit++))!=0)ingredients[i]=pair.Choice;
        }
        var req=Pay(f,key,ingredients);
        Check(KitchenGuard.Validate(f,req,plan,out var sub)==null&&sub==(mask!=0),"mix "+key);
        req.Items[0]=req.Items[1];
        Check(KitchenGuard.Validate(f,req,plan,out _)!=null,"repeated ingredient");
        gradeTests++;
    }
}
Check(recipes.Count==149 && PackArt.Art.Count==54);
foreach(var (tpl,key) in PackArt.Art){
    bool edible=(key>=101&&key<=111) || (key<=83||key>=201&&key<=233)&&key%10 is 2 or 3;
    Check((PackArt.EdibleKey(tpl)==key)==edible,"art "+key);
}
Console.WriteLine($"Bench: 13 plans. Kitchen: {KitchenRecipes.Plans.Length} total rows, {gradeTests} grade combinations across active dishes. Item keys: {PackArt.Art.Count}.");
Console.WriteLine("All pure DTO checks passed. Game, native delivery, actual persistence, graphics and HE remain untested.");

if(args.Length>0){
    Directory.CreateDirectory(args[0]);
    var snapshot=new {
        catalog=ProduceRegistration.Catalog(),
        art=PackArt.Art,
        recipes=recipes.Order(),
        supplies=new[]{Produce.NutrientOffer,Produce.MediumOffer},
        kitchen=KitchenRecipes.Plans.Select(p=>new {p.Product,p.Number,p.Ingredients,p.Level,p.Minutes,p.Servings}),
    };
    File.WriteAllText(Path.Combine(args[0],"catalog.json"),JsonSerializer.Serialize(snapshot));
    foreach(var item in new[]{202,203,212,213,222,223,232,233,108,109,110,111})Bites.Export(item,args[0]);
}
