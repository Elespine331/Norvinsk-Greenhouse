using UnityEngine;
using UnityEngine.Rendering;

namespace GreenhouseLab;

internal sealed partial class Room {
    // The range and Reserve D-2 use the same two game-owned references in build 48982.
    // Never instantiate the range prefab or attach its interaction, collider or LODGroup.
    private const string ReleaseMeshId = "Old_Electrical_Atlas_Part_1_02_LOD0";
    private const string ReleaseMatId = "Old_Electrical_Atlas_Part_1_Materials";
    private Mesh releaseMesh;
    private Material releaseMaterial;
    private bool releaseChecked;

    private static bool IsReleaseMesh(Mesh m) =>
        m != null && m.vertexCount == 210 && m.subMeshCount == 1 && m.name == ReleaseMeshId
        && (m.bounds.size - new Vector3(.232126f, .153410f, .157570f)).sqrMagnitude < .000004f;
    private static bool IsReleaseFinish(Material mat) =>
        mat != null && (mat.name == ReleaseMatId || mat.name == ReleaseMatId+" (Instance)")
        && mat.shader != null && mat.shader.isSupported;

    private void ResolveRelease() {
        releaseChecked = true;
        // The unbuilt range can be inactive. Scene roots and Transform.Find include inactive children.
        foreach (var area in scene.GetRootGameObjects()) {
            if (area == null || area.name != "12_shooting_range") continue;
            foreach (var p in new[] {
                "level2/highlight_transform/Old_Electrical_Atlas_Part_1_02/",
                "level3/highlight_transform/Old_Electrical_Atlas_Part_1_02 (1)/"
            }) {
                var t = area.transform.Find(p+ReleaseMeshId);
                if (t == null) continue;
                var filter = t.GetComponent<MeshFilter>();
                var surface = t.GetComponent<MeshRenderer>();
                if (filter == null || surface == null || surface.isPartOfStaticBatch) continue;
                var mesh = filter.sharedMesh;
                var mat = surface.sharedMaterial;
                if (!IsReleaseMesh(mesh) || !IsReleaseFinish(mat)) continue;
                releaseMesh = mesh;
                releaseMaterial = mat;
                Info("D2 reference from shooting range "+p+ReleaseMeshId);
                return;
            }
        }
        // Some hideout configurations prune or reparent alternate upgrades.
        // One room-local lookup of already resident objects only, never load the Reserve scene.
        foreach (var mesh in Resources.FindObjectsOfTypeAll<Mesh>())
            if (IsReleaseMesh(mesh)) { releaseMesh = mesh; break; }
        if (releaseMesh != null) {
            foreach (var mat in Resources.FindObjectsOfTypeAll<Material>()) {
                if (mat != null && mat.name == ReleaseMatId && IsReleaseFinish(mat)) {
                    releaseMaterial = mat;
                    Info("D2 reference from resident game assets");
                    return;
                }
            }
        }
        Info("D2 reference unavailable, using fallback");
    }

    // x,y is the middle of the wall footprint. z is the supporting surface, not the front of the case.
    private bool TryMountRelease(float x, float y, float z, bool inside) {
        GameObject display = null;
        try {
            if (!releaseChecked) ResolveRelease();
            if (releaseMesh == null || releaseMaterial == null) return false;
            // D-2 has the transformer's factory plate upside down. Use the
            // upright orientation found in the range, with Z still facing out.
            var direction = inside ? Vector3.forward : Vector3.back;
            var rotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.AngleAxis(90, Vector3.forward);
            var c = releaseMesh.bounds.center;
            var pivot = new Vector3(x,y,z) - rotation * new Vector3(c.x,c.y,0);
            display = new GameObject(inside ? "GH D2 release inner" : "GH D2 release outer");
            display.transform.SetParent(root.transform,false);
            display.transform.localPosition = pivot;
            display.transform.localRotation = rotation;
            display.AddComponent<MeshFilter>().sharedMesh = releaseMesh;
            var renderer = display.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = releaseMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            Info($"D2 release {(inside ? "inner" : "outer")} shared {releaseMesh.name} / {releaseMaterial.name} at {renderer.bounds}");
            return true;
        }
        catch (Exception e) {
            if (display != null) { display.SetActive(false); UnityEngine.Object.Destroy(display); }
            Info("D2 reference skipped: "+e.Message);
            return false;
        }
    }
}
