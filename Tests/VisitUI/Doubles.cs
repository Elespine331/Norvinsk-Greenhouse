// Narrow stand-ins for IL2CPP handles, Unity controls and the EFT stack.
// The real camera, mesh build, game inventory and network are never invoked.
global using static Checks;
global using EFT.UI.Screens;
global using EFT.UI;
global using UnityEngine;
global using UnityEngine.UI;
static class Checks {
    public static int Total;
    public static void Check(bool test,string label){
        Total++;
        if(!test)throw new Exception(label+" @"+Time.frameCount);
    }
}
namespace UnityEngine {
    public static class Time { public static float unscaledTime=100;public static int frameCount=3; }
    public static class Mathf { public static float Clamp01(float x)=>Math.Clamp(x,0,1); }
    public class CanvasGroup {public bool interactable=true,blocksRaycasts=true;public float alpha=1;}
    public class Transform(GameObject host) {
        public GameObject gameObject=host;
        public Transform parent;
        public int childCount;
        public string name;
    }
    public class GameObject {
        public readonly Transform transform;
        public GameObject(){transform=new(this);}
        public bool activeSelf=true;
        public bool activeInHierarchy=>activeSelf&&(transform.parent?.gameObject.activeInHierarchy??true);
        public int activations;
        public void SetActive(bool v){activations++;activeSelf=v;}
        public object group;
        public T AddComponent<T>() where T:class,new(){var value=new T();group=value;return value;}
    }
    public struct Color { public float a,r; }
}
namespace UnityEngine.UI {
    public class RawImage {public bool enabled=true;public Color color=new(){a=.76f,r=.25f};}
    public class ScrollRect {public float verticalNormalizedPosition=.272f;public int stops;public void StopMovement()=>stops++;}
    public class LayoutRebuilder {public static void ForceRebuildLayoutImmediate(object o){}}
}
namespace Il2CppSystem {
    internal class Action<T>(System.Action<T> action) {
        private static int count;
        public nint Pointer=++count;
        public void Invoke(T flag)=>action(flag);
        public static implicit operator Action<T>(System.Action<T> a)=>new(a);
    }
}
namespace EFT.UI.Screens {
    public enum EEftScreenType { None, Hideout, FleaMarket, Traders, MainMenu, Inventory, Trader }
    public class EftScreenManager {
        public static EftScreenManager Instance=new();
        public EftScreenManager CurrentScreenController=>this;
        public EEftScreenType ScreenType;
    }
}
namespace EFT.UI {
    public class MenuUI {
        public static MenuUI Instance=new();
        public static bool Instantiated=true;
        public MenuUI TradingScreen=>this;
        public MenuUI _ragfairScreen=>this;
        public bool isActiveAndEnabled=false;
    }
}
namespace GreenhouseLab {
    class Item {public string StringTemplateId;}
    class Preview {
        public Item _currentItem;
        public GameObject _originalObject;
        public Node _positionedObject;
        public object WeaponPreviewCamera=new();
    }
    class Node {public GameObject gameObject=new();}
    class Output {
        public RawImage _rawImage=new(),late;
        public T GetComponent<T>() where T:class=>late as T;
    }
    class ItemSpecificationPanel {
        static int next;
        public nint Pointer=++next;
        public Item _item=new();
        public bool isActiveAndEnabled=true;
        public Output _cameraImage=new();
        public Preview _weaponPreview=new();
    }
    class Plugin {
        public static Plugin Journal=new();
        public static void Trace(string msg){}
        public void LogWarning(string msg){}
    }
    class ModelAssets {
        public static bool HasIdle=false;
        public static int calls;
        public static void Prune(float now)=>calls++;
        public static void Clear(){}
    }
    class ItemIcon{}
    internal static partial class PackArt {
        internal static IEnumerable<string> Templates=>Keys.Keys;
        internal static int ItemCount=>entries.Count;
        internal static bool HasMesh(string id){
            int k=Key(id);
            return k is 2 or 3 || entries.TryGetValue(IsChoice(k)&&k<90?k-1:k,out var entry)&&entry.Mesh.Length>0;
        }
        internal static bool IconsReady;
        public static int icons;
        public static object SlotIcon(string t){
            icons++;
            return IconsReady&&entries[Key(t)].Icon.Length>0?t:null;
        }
    }
    internal static partial class TomatoPack {
        static int built,freed,attempts;
        static bool fail,throws;
        static void Install(){installed=true;PackArt.Install();}
        class Display {
            public string Code;
            public GameObject Model,Child;
            public void Release(){if(Child!=null)freed++;Child=null;}
        }
        static bool Build(Display d,object cam){
            attempts++;
            if(throws)throw new InvalidOperationException();
            if(fail||!PackArt.HasMesh(d.Code))return false;
            built++;
            d.Child=new();
            return true;
        }
    }
    internal sealed partial class Room {
        class IconImage { public object sprite; public int color; public bool enabled; }
        class SlotCell {public int IconCrop=int.MinValue; public IconImage Icon=new();}
        record SlotState(int Crop);
        static int Ink(int rgb,byte alpha)=>alpha;
        static object PlantSprite()=>"plant";
        class Button {public Il2CppSystem.Action<bool> _onClick;}
        class NativeLine {
            public Row Row=new();
            public Il2CppSystem.Action<bool> Buy,OriginalBuy;
            public Row Offer=new();
        }
        class Row {
            public Button _buyButton=new();
            public nint Pointer=2;
            public Row Scheme=>this;
            public string _id="crop-02B",Recipe="crop-02B";
        }
        class Panel:Node {
            public T GetComponent<T>() where T:class=>gameObject.group as T;
            public object _currentStageContainer=new();
            public Panel _searchInputField=>this;
            public string text="草莓",lastSearch;
            public void SetTextWithoutNotify(string value)=>text=value;
            public void Search(string value)=>lastSearch=value;
            public int updated;
            public void UpdateViews()=>updated++;
            public ScrollRect scroll=new();
            public T GetComponentInParent<T>() where T:class=>scroll as T;
        }
        class NativeList {
            public Panel Panel=new(),Frame=new();
            public bool Ready=true,BenchPage,Revealed;
            public int Owner=3;
            public Dictionary<nint,NativeLine> Lines=new();
            public MarketVisit Visit;
        }
        private partial class Screen {
            public Screen _session=>this;
            public nint Pointer=44;
            public bool isActiveAndEnabled=true,_areaScreenSuspended,_firstPerson;
            public Screen _areaSubstrate,_customizationPanel;
            public Screen _hideoutRear=>this;
        }
        class Home {
            public int recount;
            public void RecalculatePlayerItems()=>recount++;
        }
        Home home=new();
        Screen screen=new();
        Node uiRoot=new();
        bool boardUp=true,screenVisible=true,BoardBusy,buildPage,benchPage;
        bool BoardOpen=>boardUp&&screenVisible;
        NativeList menu=new();
        int SelectedSlot=3,target=2,closed,show,hide;
        float nextBedUpdate=52,nextUiUpdate=33,railCheckAt=15;
        object request,askSeed=new(),confirm=new(),supplies=new();
        string pending,waiting;
        (int slot,string command)? queuedCheck;
        void ToggleBoard(bool on){boardUp=on;if(!on){CloseNative();HideBedView();}}
        void CloseNative(){closed++;if(menu!=null)ReleasePurchases(menu);menu=null;}
        void HideBedView()=>hide++;
        void ShowBedView()=>show++;
    }
}
