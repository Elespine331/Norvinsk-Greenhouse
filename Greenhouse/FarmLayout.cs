using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreenhouseLab;

// World space is only crossed here. Everything inside a farm (including late crop
// spawns) uses the original equipment coordinates and the same six server slots.
internal enum FarmPlace { Corridor, Far, Waiting, Conflict, Unavailable }
internal readonly record struct FarmLayout(FarmPlace Place,Transform Anchor,Action<GameObject,string> LockIcon=null) {
    internal bool Physical=>Place is FarmPlace.Corridor or FarmPlace.Far;
    internal bool Annex=>Place==FarmPlace.Far;
    internal Vector3 Origin=>Annex?Anchor.position-new Vector3(.9f,0,12.85f):Vector3.zero;
    internal Vector3 World(Vector3 at)=>at+Origin;
    internal Vector3 Local(Vector3 at)=>at-Origin;
    internal string Note=>Ui.Access(Place);
    internal bool Same(FarmLayout other)=>Place==other.Place && Anchor!=null && Anchor==other.Anchor;
}

// An optional room provider owns the shell. Furnishers do not own the connection
// or create/duplicate any production data. Only resolve on a real bunker visit.
internal interface IRoomProvider {
    bool RaidCopy {get;}
    FarmLayout Resolve(Scene scene,Transform fallback);
    void Forget();
}
