// Offline reproduction of the EFT 48982 prefab hierarchy. No live game, callbacks or saves.
using EFT.Hideout;

namespace EFT { enum EAreaType { Gym, Kitchen } }
namespace EFT.Hideout {
    record Template(EFT.EAreaType Type=EFT.EAreaType.Gym);
    class AreaData {public Template Template=new();}
    class TestImage(GameObject obj){
        public GameObject gameObject=obj;
        public float fillAmount;
        public Color color;
        public object sprite;
    }
    class AreaIcon {
        public AreaData Data=new();
        public GameObject host=new(),layer=new(),_producingIcon=new(),_producingProgressState=new(),_producingReadyState=new();
        public Transform transform=>host.transform;
        public object _defaultSprite=new(),_readyToPerformSprite=new();
        public TestImage BackgroundImage,_producingImage;
        public AreaIcon(){
            layer.transform.parent=transform;
            layer.transform.name="ProducingImageContainer";
            layer.transform.childCount=2;
            _producingProgressState.transform.parent=_producingReadyState.transform.parent=layer.transform;
            _producingImage=new(_producingProgressState);
            BackgroundImage=new(host){sprite=_defaultSprite};
        }
    }
    class AreaPanel {
        public AreaData Data=new();
        public AreaIcon AreaIconCreated=new();
        public GameObject _statusObject=new();
    }
    class AreaWorldPanel:AreaPanel {}
    enum EDetailsType { ItemsReady, Producing, Fuel }
    class AreaDetailsData {public EDetailsType Type;}
    class DetailsPanel {public GameObject gameObject=new();}
    class Details {
        public AreaData _data=new();
        public AreaDetailsData _importantDetails=new(){Type=EDetailsType.ItemsReady};
        public DetailsPanel _importantDetailsPanel=new();
        public Dictionary<AreaDetailsData,DetailsPanel> _views=new();
    }
}
namespace GreenhouseLab {
    internal sealed partial class Room {
        private partial class Screen {
            public AreaWorldPanel[] _areaWorldPanels=[];
            public AreaData _dataToShow=new();
            public AreaPanel _areaPanel=new();
            public Details _areaDetailsPanel=new();
        }
        private record Plot(int batch,int elapsed,int total,bool ready=false);
        private record Bench(long started,int elapsed,int total,bool ready=false,bool interrupted=false);
        private record Snapshot(bool power,Plot[] beds,Bench[] bench);
        private record Producer(List<int> Schemes);
        private Producer garden=new([1,2]);
        private int checkedSchemes=2;
        private bool ownProducer=true;
        private AreaPanel gymRail=new();
        private Snapshot state;
        private void Paint(Snapshot value){
            state=value;plantBadge=ProductionBadge.Read(value);RefreshGym();
        }
        private void RefreshGym(){Time.unscaledTime+=.26f;TrimGymNotifications();}
        public static void CheckBadges(){
            var room=new Room {soleGymProducer=true};
            var gym=new AreaWorldPanel();
            var kitchen=new AreaWorldPanel {Data=new(){Template=new(EFT.EAreaType.Kitchen)}};
            room.screen._areaWorldPanels=[kitchen,gym];
            var detail=room.screen._areaSubstrate=new Screen();
            var fuel=new DetailsPanel();
            detail._areaDetailsPanel._views.Add(new(){Type=EDetailsType.Fuel},fuel);
            var map=gym.AreaIconCreated;
            var rail=room.gymRail.AreaIconCreated;
            var title=detail._areaPanel.AreaIconCreated;
            var plant=new AreaIcon();
            var row=new AreaIcon();
            var empty=new Snapshot(true,[],[]);
            // Same six plots as the Lab's EngResume harvest. Remaining timers
            // are independent of slot choice and of the Gym's native tween.
            var before=new Snapshot(true,[new(1,3632,9000),new(1,3722,4500),new(2,21,4500),
                new(1,2327,13500),new(1,15750,15750,true),new(1,6602,11250)],[]);
            var after=new Snapshot(true,[new(1,3787,9000),new(1,3877,4500),new(2,176,4500),
                new(1,2482,13500),new(0,0,0),new(1,6757,11250)],[]);
            room.Paint(empty with {beds=[new(1,0,4500)]});
            plant._producingIcon.SetActive(false);
            room.DrawPlantProduction(plant,true);
            Check(plant._producingIcon.activeSelf&&!plant._producingProgressState.activeSelf,"instant gear at zero progress");
            room.Paint(before);
            room.DrawPlantProduction(plant,true);
            Check(!plant._producingIcon.activeSelf,"hide gear for ready crops");
            Check(plant.BackgroundImage.sprite==plant._readyToPerformSprite&&!plant._producingProgressState.activeSelf,"ripe overrides five jobs");
            Check(!detail._areaDetailsPanel._importantDetailsPanel.gameObject.activeSelf&&fuel.gameObject.activeSelf,"only production details");
            Check(kitchen.AreaIconCreated.layer.activeSelf,"unrelated native facility");
            room.Paint(after);
            foreach(var icon in new[]{plant,row}){
                room.DrawPlantProduction(icon,true);
                Check(icon.BackgroundImage.sprite==icon._defaultSprite&&icon._producingProgressState.activeInHierarchy,"resume greenhouse stripe");
                Check(icon._producingImage.fillAmount==3877f/4500&&icon._producingImage.color.a==1,"next harvest, both shortcuts");
            }
            foreach(var icon in new[]{map,rail,title}){
                Check(!icon.layer.activeSelf&&icon.host.activeInHierarchy,"only mask native progress parent");
                for(int frame=0;frame<60;frame++){
                    icon._producingProgressState.SetActive(true);
                    icon._producingImage.fillAmount=frame/60f;
                    Check(!icon._producingProgressState.activeInHierarchy,"later native tween cannot repaint the Gym");
                }
                Check(icon.layer.activations==1,"no repeated toggles while bound");
            }
            var header=new AreaIcon();
            header._producingProgressState.SetActive(false);
            room.DrawPlantProduction(header,false);
            Check(!header._producingProgressState.activeSelf,"do not cover construction header");
            var paused=after with {power=false};
            room.Paint(paused);
            room.DrawPlantProduction(plant,true);
            Check(!plant._producingProgressState.activeSelf&&!plant._producingIcon.activeSelf&&!room.plantBadge.Ready,"no running badge while power is off");
            room.Paint(before with {power=false});
            Check(room.plantBadge.Ready,"already ready remains harvestable");
            room.Paint(after with {bench=[new(1,10,100)]});
            Check(room.plantBadge.Fill==.1f,"shortest time, not highest percentage");
            room.Paint(after with {bench=[new(1,100,100,true)]});
            Check(room.plantBadge.Ready&&room.plantBadge.Fill==0,"bench ready priority");
            room.Paint(empty with {bench=[new(1,30,100,false,true)]});
            Check(!room.plantBadge.Ready&&room.plantBadge.Fill==0,"interrupted propagation");
            room.Paint(empty with {beds=[new(0,0,0),new(1,100,100)]});
            Check(!room.plantBadge.Ready&&room.plantBadge.Fill<1,"wait for server confirmation");
            map._producingIcon.SetActive(true);
            room.Paint(empty);
            Check(room.plantBadge==default&&!map.layer.activeSelf&&!map._producingIcon.activeSelf,
                "idle after last harvest, no residual tween or gear");
            Time.unscaledTime+=1f;
            room.ownProducer=false;room.RefreshGym();
            Check(map.layer.activeSelf&&rail.layer.activeSelf&&title.layer.activeSelf,"release when ownership changes");
            room.ownProducer=true;room.soleGymProducer=false;room.Paint(after);
            Check(map.layer.activeSelf,"leave a mixed producer list alone");
            room.soleGymProducer=true;room.checkedSchemes++;room.RefreshGym();
            Check(map.layer.activeSelf,"do not mask on an unknown scheme count");
            room.checkedSchemes--;room.RefreshGym();
            var replaced=gym.AreaIconCreated=new();
            room.RefreshGym();
            Check(map.layer.activeSelf&&!replaced.layer.activeSelf,"release replaced icon");
            room.screen._areaSubstrate=null;room.RefreshGym();
            Check(title.layer.activeSelf,"details panel close");
            room.ReleaseGymMasks();
            Check(replaced.layer.activeSelf&&rail.layer.activeSelf,"restore on teardown");
            replaced.layer.SetActive(false);room.RefreshGym();room.ReleaseGymMasks();
            Check(!replaced.layer.activeSelf,"do not enable a previously inactive layer");
            replaced.layer.SetActive(true);replaced._producingIcon.SetActive(true);
            replaced.layer.transform.childCount=3;room.RefreshGym();
            Check(replaced.layer.activeSelf&&replaced._producingIcon.activeSelf,"unexpected prefab must be left alone");
            room.ReleaseGymMasks();
            Console.WriteLine("Badges: harvest with five growing plots, power, propagation, late native tweens, mixed producers and restore.");
        }
    }
}
