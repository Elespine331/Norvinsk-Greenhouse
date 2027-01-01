namespace GreenhouseLab;
internal static partial class TomatoPack {
    private static void Tick(float delay=.016f){
        Time.frameCount++;Time.unscaledTime+=delay;Poll();
    }
    private static ItemSpecificationPanel ItemPanel(string id){
        var p=new ItemSpecificationPanel();
        p._item.StringTemplateId=id;
        p._weaponPreview._currentItem=p._item;
        return p;
    }
    private static bool Visible(RawImage image)=>image.color.a==.76f&&image.color.r==.25f;
    internal static void Run(){
        Poll();
        Check(PackArt.ItemCount==54&&PackArt.Templates.Count()==54,"real archive index");
        int dishes=0,produce=0;
        foreach(string key in PackArt.Templates){
            var p=ItemPanel(key);
            var image=p._cameraImage._rawImage;
            Check(PackArt.CanPreview(key)&&PackArt.HasMesh(key),"missing art "+key);
            Shown(p);
            Check(image.color.a==0&&image.enabled,"same call mask");
            for(int i=0;i<3;i++){Tick();Check(image.color.a==0,"loading mask");}
            p._weaponPreview._originalObject=new();
            int prior=built;
            Tick();
            Check(image.color.a==0&&built==prior+1,"hold first render "+key);
            Poll();
            Check(image.color.a==0,"do not reveal in same frame");
            Tick();
            Check(Visible(image)&&live[p.Pointer].Code==key,"visible after model frame");
            Tick(.12f);
            Check(built==prior+1,"no duplicate build");
            Closed(p);
            Check(Visible(image)&&panels.Count==0&&live.Count==0&&built==freed,"cleanup");
            int art=PackArt.EdibleKey(key);
            if(art is >=101 and <=111)dishes++;else if(art>=0)produce++;
        }
        Check(produce==26&&dishes==11,"all regular + choice, all dishes");
        string veg=FarmSpecies.ItemId(10,2), salad="676900000000000000000101", original="native-ration";
        var a=ItemPanel(veg);
        var b=ItemPanel(salad);
        var first=a._cameraImage._rawImage;
        var second=b._cameraImage._rawImage;
        Shown(a);Shown(b);
        a._weaponPreview._originalObject=new();
        b._weaponPreview._originalObject=new();
        b._weaponPreview._currentItem=new Item{StringTemplateId=original};
        Tick();Tick();
        Check(Visible(first)&&second.color.a==0&&live.Count==1,"two independent windows, stale donor");
        b._weaponPreview._currentItem=b._item;
        Tick();
        a._item=new Item{StringTemplateId=original};Shown(a);
        Check(Visible(first)&&live.Count==1&&panels.Count==1,"recycled vanilla releases one insert");
        Tick();Check(Visible(second),"second still works");
        b._item=new Item{StringTemplateId=veg};Shown(b);
        Check(second.color.a==0&&live.Count==0,"pending other GH item");
        b._item=new Item{StringTemplateId=original};Shown(b);
        Check(Visible(second)&&panels.Count==0,"switch to vanilla before ready");
        Shown(b);Tick(.15f);
        Check(Visible(second)&&live.Count==0,"regular ration untouched");
        var q=ItemPanel(veg);var im=q._cameraImage._rawImage;
        q.isActiveAndEnabled=false;im.enabled=false;
        Shown(q);Tick();
        Check(im.color.a==0&&!im.enabled,"no change to native enable state");
        q.isActiveAndEnabled=true;
        im.enabled=true;
        q._weaponPreview._positionedObject=new();
        q._weaponPreview.WeaponPreviewCamera=null;
        Tick();
        Check(im.color.a==0,"delayed camera");
        q._weaponPreview.WeaponPreviewCamera=new();
        Tick(.12f);Tick();
        Check(Visible(im)&&im.enabled,"alternate model and delayed camera");Closed(q);
        im.color=new Color{a=0,r=.25f};Shown(q);Closed(q);
        Check(im.color.a==0,"native alpha already zero");
        q._cameraImage.late=new();q._cameraImage._rawImage=null;
        Shown(q);
        Check(q._cameraImage.late.color.a==0,"raw image available before native pointer");
        q._cameraImage._rawImage=new();
        Tick();
        Check(Visible(q._cameraImage.late)&&q._cameraImage._rawImage.color.a==0,"output changed ownership");
        Clear();Check(Visible(q._cameraImage._rawImage)&&panels.Count==0&&built==freed,"cleanup while loading");
        q._weaponPreview._positionedObject=null;
        q._weaponPreview._originalObject=null;
        Shown(q);Tick();Tick(6);
        q._weaponPreview._originalObject=new();Tick(.12f);
        Check(q._cameraImage._rawImage.color.a==0&&live.Count==1,"6s disk stall must still attach");
        Tick();Check(Visible(q._cameraImage._rawImage),"slow load reveals");Closed(q);
        fail=true;Shown(q);Tick();Tick(5.2f);fail=false;
        Check(Visible(q._cameraImage._rawImage)&&panels.Count==0,"bad asset fails open");
        throws=true;Shown(q);Tick();throws=false;
        Check(Visible(q._cameraImage._rawImage)&&panels.Count==0,"exception cleanup");
        for(int i=0;i<40;i++){
            Shown(q);Tick();Tick();Closed(q);
            Check(panels.Count==0&&live.Count==0&&built==freed,"cycles");
        }
        int prune=ModelAssets.calls,priorBuilds=attempts;
        for(int i=0;i<120;i++)Tick();
        Check(prune==ModelAssets.calls&&attempts==priorBuilds,"no idle preview work");
        Console.WriteLine($"Inspection: actual index {PackArt.ItemCount} templates, {produce} crop grades, {dishes} dishes. Simulated attachment {built} / release {freed}; 40 repeats, 120 idle frames.");
    }
}
internal sealed partial class Room {
    private static void Rails(){
        for(int c=0;c<FarmSpecies.Count;c++){
            var cell=new SlotCell();
            PackArt.IconsReady=false;
            Icon(cell,new(c),false);
            Check(cell.Icon.enabled&&(string)cell.Icon.sprite=="plant"&&cell.Icon.color==58,"dim default");
            PackArt.IconsReady=true;
            Icon(cell,new(c),false);
            int count=PackArt.icons;
            Check((string)cell.Icon.sprite==FarmSpecies.ItemId(c,2)&&cell.Icon.color==255,"late icon "+c);
            Icon(cell,new(c),false);
            Check(count==PackArt.icons,"cached icon");
            Icon(cell,new(-1),true);
            Check(cell.Icon.color==22&&(string)cell.Icon.sprite=="plant","locked cell");
        }
        Console.WriteLine("Rail: 13 crops, late icon index, native icon reuse and locked states.");
    }
    private bool Step(EEftScreenType type,bool available,float delta=.2f){
        Time.unscaledTime+=delta;
        EftScreenManager.Instance.ScreenType=type;
        if(boardUp&&menu?.Visit!=null&&HoldForMarket(menu,available))return true;
        if(!available&&boardUp)ToggleBoard(false);
        screenVisible=available;
        return false;
    }
    private int purchases;
    private bool full;
    private NativeLine NewLine(){
        var line=new NativeLine();
        line.Row._buyButton._onClick=(System.Action<bool>)(x=>{purchases++;full=x;});
        menu.Lines.Add(line.Row.Pointer,line);
        BindPurchase(menu,line);BindPurchase(menu,line);
        return line;
    }
    private void Visit(int slot,bool bench,bool tradingTab){
        SelectedSlot=menu.Owner=slot;
        benchPage=menu.BenchPage=bench;
        var n=menu;
        var line=NewLine();
        var button=line.Row._buyButton;
        for(int i=0;i<20;i++){
            request=new();pending="info";queuedCheck=null;
            bool flag=i%2==0;
            button._onClick.Invoke(flag);
            Check(purchases==i+1&&full==flag&&n.Visit!=null,"forward EFT action once");
            if(flag)Check(Step(EEftScreenType.None,false),"transition");
            MenuUI.Instance.isActiveAndEnabled=tradingTab;
            var market=tradingTab?EEftScreenType.Traders:EEftScreenType.FleaMarket;
            Check(Step(market,false),"market held");
            Check(!BoardOpen&&n.Frame.gameObject.activeInHierarchy&&hide==0&&show==0,"market keeps camera and facility");
            var group=n.Frame.GetComponent<CanvasGroup>();
            Check(group!=null&&!group.interactable&&!group.blocksRaycasts&&group.alpha==1,"block only cloned frame input");
            button._onClick.Invoke(!flag);Check(purchases==i+1,"background click");
            n.Panel.text="";n.Panel.scroll.verticalNormalizedPosition=1;
            Step(market,false,25);
            Step(EEftScreenType.Hideout,false);
            Check(!Step(EEftScreenType.Hideout,true)&&n.Visit==null,"return");
            Check(BoardOpen&&menu==n&&show==0&&hide==0&&n.Frame.gameObject.activations==0,"resume without camera or frame toggles");
            Check(group==n.Frame.GetComponent<CanvasGroup>()&&group.interactable&&group.blocksRaycasts,"restore input on the same frame");
            Check(n.Panel.text=="草莓"&&n.Panel.lastSearch=="草莓"&&n.Panel.scroll.verticalNormalizedPosition==.272f,"same filter/scroll");
            Check(home.recount==i+1&&n.Panel.updated==i+1&&queuedCheck==(target,"info")&&supplies==null,"stock refresh");
            Check(n.Owner==slot&&n.BenchPage==bench&&n.Revealed&&button._onClick==line.Buy,"page, slot, button retained");
        }
        var before=line.OriginalBuy;
        ReleasePurchases(n);
        Check(button._onClick==before&&line.Buy==null&&line.OriginalBuy==null,"restore only own button");
        MenuUI.Instance.isActiveAndEnabled=false;
    }
    public static void Run(){
        Rails();
        for(int slot=0;slot<6;slot++){
            new Room().Visit(slot,false,false);
            new Room().Visit(slot,false,true);
        }
        new Room().Visit(1,true,true);
        var r=new Room();var n=r.menu;var line=r.NewLine();
        var wrapper=line.Buy;
        r.SelectedSlot=0;wrapper.Invoke(true);
        r.SelectedSlot=3;r.BoardBusy=true;wrapper.Invoke(true);r.BoardBusy=false;
        line.Row._id="other";wrapper.Invoke(true);line.Row._id=line.Offer.Recipe;
        n.Ready=false;wrapper.Invoke(true);n.Ready=true;
        Check(r.purchases==0&&n.Visit==null,"reject wrong owner, busy, recycled scheme and stale page");
        wrapper.Invoke(false);r.Step(EEftScreenType.Hideout,true,3.5f);
        Check(n.Visit==null&&r.BoardOpen,"locked market");
        wrapper.Invoke(false);r.Step(EEftScreenType.Inventory,false);
        Check(!r.BoardOpen&&r.closed==1,"inventory exit");
        wrapper.Invoke(false);Check(r.purchases==2&&n.Visit==null,"stale callback");
        r=new Room();line=r.NewLine();line.Buy.Invoke(false);
        r.Step(EEftScreenType.FleaMarket,false);r.Step(EEftScreenType.MainMenu,false);
        r.Step(EEftScreenType.Hideout,true);
        Check(r.show==0&&r.hide==1&&r.closed==1&&!r.BoardOpen,"release camera once on actual exit");
        r=new Room();line=r.NewLine();line.Buy.Invoke(false);
        r.Step(EEftScreenType.FleaMarket,false);r.screen.Pointer++;
        r.Step(EEftScreenType.Hideout,true);
        Check(r.show==0&&!r.BoardOpen,"no session crossover");
        r=new Room();line=r.NewLine();line.Buy.Invoke(false);
        r.Step(EEftScreenType.FleaMarket,false);r.screen._areaSubstrate=new();
        r.Step(EEftScreenType.Hideout,false);
        Check(r.show==0&&!r.BoardOpen,"another native facility");
        r=new Room();line=r.NewLine();line.Buy.Invoke(false);
        r.Step(EEftScreenType.None,false);
        r.Step(EEftScreenType.Hideout,true);
        Check(!r.BoardOpen&&r.show==0,"unconfirmed trip");
        r=new Room();line=r.NewLine();line.Buy.Invoke(true);r.Step(EEftScreenType.FleaMarket,false);
        r.menu.Panel=null;r.Step(EEftScreenType.Hideout,true);
        Check(r.menu==null&&r.BoardOpen&&r.nextUiUpdate==0&&r.SelectedSlot==3,"lost panel rebind request");
        r=new Room();line=r.NewLine();
        var button=line.Row._buyButton;
        button._onClick=(System.Action<bool>)(_=>throw new InvalidOperationException());
        r.BindPurchase(r.menu,line);
        try{line.Buy.Invoke(true);throw new Exception("must forward");}catch(InvalidOperationException){}
        Check(r.menu.Visit==null,"original action threw");
        var other=button._onClick=(System.Action<bool>)(_=>{});
        ReleasePurchases(r.menu);
        Check(button._onClick==other,"leave external replacement alone");
        r=new Room();r.NewLine();r.Step(EEftScreenType.FleaMarket,false);r.Step(EEftScreenType.Hideout,true);
        Check(!r.BoardOpen&&r.show==0,"ordinary exit");
        r=new Room();line=r.NewLine();line.Buy.Invoke(true);
        MenuUI.Instance.isActiveAndEnabled=true;
        Check(r.Step(EEftScreenType.Hideout,false),"lagging stack with trading tab");
        r.Step(EEftScreenType.Hideout,true);
        Check(r.BoardOpen&&r.show==0&&r.hide==0&&r.menu.Visit==null,"hideout wins over stale tab");
        MenuUI.Instance.isActiveAndEnabled=false;
        r=new Room();line=r.NewLine();line.Buy.Invoke(true);
        r.Step(EEftScreenType.None,false);r.Step(EEftScreenType.None,false,4f);
        Check(!r.BoardOpen&&r.closed==1,"timed out while switching");
        r=new Room();line=r.NewLine();line.Buy.Invoke(true);
        r.Step(EEftScreenType.FleaMarket,false);
        r.request=new();r.pending="info";r.queuedCheck=(1,"board");
        r.Step(EEftScreenType.Hideout,true);
        Check(r.queuedCheck==(1,"board"),"never replace pending user request with stock query");
        r=new Room();line=r.NewLine();
        var prior=r.menu.Frame.gameObject.AddComponent<CanvasGroup>();
        prior.interactable=false;prior.alpha=.6f;
        line.Buy.Invoke(true);
        r.Step(EEftScreenType.FleaMarket,false);
        Check(!prior.interactable&&!prior.blocksRaycasts&&prior.alpha==.6f,"preserve opacity in background");
        r.Step(EEftScreenType.Hideout,true);
        Check(!prior.interactable&&prior.blocksRaycasts&&prior.alpha==.6f,"respect original input restrictions");
        Console.WriteLine("Navigation: 260 simulated round trips, 6 slots + propagation, 2 EFT screen paths, stale rows, locked, errors and exits.");
    }
}
static class Program {
    public static void Main(){
        TomatoPack.Run();
        Room.Run();
        Room.CheckBadges();
        Console.WriteLine("PASS: "+Checks.Total+" offline assertions. Mock screens and preview builds, no Unity rendering or live gameplay.");
    }
}
