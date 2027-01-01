// Original Harvest13 meshes only. No new materials, renderers, bones or frame callbacks.
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using N = System.Numerics.Vector3;
using static System.MathF;

namespace GreenhouseLab;

internal static class FreshPortion {
    // Input: original, unscaled, right-handed archive coordinates. Output meshes are uploaded.
    // 0 is the fruit, centred on its flesh. The other two shapes show successive
    // bites (radish), or remaining pairs and singles in the sleeve (berries).
    internal static Mesh[] Build(int key, ReadOnlySpan<Vector3> p, ReadOnlySpan<Vector2> uv, ReadOnlySpan<int> faces) {
        if (key is not (212 or 213 or 232 or 233)) return null;
        bool berry = key >= 232;
        if (p.Length != (berry ? 7781 : 5512) || uv.Length != p.Length || faces.Length != 3 * (berry ? 10468 : 8496))
            throw new InvalidDataException("Harvest13 portion layout");
        var meshes = new Mesh[3];
        var source = new Source(p, uv, faces, berry);
        int first = berry ? 13 : 2, second = berry ? 12 : 0;
        string name = "GH fresh " + key + " ";
        try {
            var one = source.Read(first);
            meshes[0] = one.Shape(0).Upload(name + "whole");
            if (!berry) {
                meshes[1] = one.Shape(1).Upload(name + "first bite");
                meshes[2] = one.Shape(2).Upload(name + "second bite");
            } else {
                var two = source.Read(second);
                var bag = new Surface(722);
                two.InBag(bag, false);
                meshes[2] = bag.Upload(name + "one in bag");
                one.InBag(bag, true);
                meshes[1] = bag.Upload(name + "two in bag");
            }
            return meshes;
        } catch {
            foreach (var m in meshes) if (m != null) UnityEngine.Object.Destroy(m);
            throw;
        }
    }

    private static N Local(Vector3 p) => new(p.x, p.y, p.z);

    private sealed class Surface(int count) {
        private readonly List<Vector3> points = new(count);
        private readonly List<Vector2> tex = new(count);
        private readonly List<int> triangles = new(count * 5);
        internal int Count => points.Count;
        internal int Add(N p, Vector2 t) {
            points.Add(new Vector3(p.X, p.Y, p.Z)); tex.Add(t);
            return Count - 1;
        }
        internal void Face(int a, int b, int c) {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }
        internal Mesh Upload(string name) {
            var mesh = new Mesh { name = name };
            try {
                mesh.vertices = RenderBudget.Native(points);
                mesh.uv = RenderBudget.Native(tex);
                mesh.SetTriangles(RenderBudget.Native(triangles), 0, true);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.UploadMeshData(true);
                return mesh;
            } catch { UnityEngine.Object.Destroy(mesh); throw; }
        }
    }

    // The exporter appends the reverse side of each leaf/sepal after all front faces.
    // Tray, liner and the two loose leaves of the punnet have no fruit owner.
    private readonly ref struct Source(ReadOnlySpan<Vector3> p, ReadOnlySpan<Vector2> uv, ReadOnlySpan<int> faces, bool berry) {
        private readonly ReadOnlySpan<Vector3> pos = p;
        private readonly ReadOnlySpan<Vector2> map = uv;
        private readonly ReadOnlySpan<int> indices = faces;
        private readonly bool fruit = berry;
        private int Owner(int i) => fruit
            ? i is >= 927 and < 6255 ? (i - 927) / 296 : i is >= 6433 and < 7603 ? (i - 6433) / 65 : -1
            : i < 4088 ? i / 1022 : (i - 4088) / 356;
        internal Piece Read(int id) {
            int main = fruit ? 296 : 1022, back = fruit ? 65 : 356, body = fruit ? 219 : 374;
            int start = (fruit ? 927 : 0) + main * id, reverse = (fruit ? 6433 : 4088) + back * id;
            int tris = fruit ? 482 : 2124, at = 3 * ((fruit ? 1264 : 0) + tris * id);
            var bottom = Local(pos[start]); var top = Local(pos[start + body - 1]);
            var center = (top + bottom) * .5f;
            var up = N.Normalize(top - bottom);
            var right = Local(pos[start + (fruit ? 101 : 174)]) - center;
            var front = N.Normalize(N.Cross(right, up));
            right = N.Cross(up, front);
            float scale = fruit ? .147f : .152f;
            float radius = N.Distance(top, bottom) * .5f * scale;
            if (!(radius is > .012f and < .028f) || !float.IsFinite(front.X)
                 || Abs(map[start].y - .26f) > .001f || Abs(map[start + body - 1].y - .49f) > .001f)
                throw new InvalidDataException("Harvest13 fruit poles");
            var result = new Piece(main + back, tris, fruit, radius);
            for (int i = 0; i < main + back; ++i) {
                int j = i < main ? start + i : reverse + i - main;
                var d = (Local(pos[j]) - center) * scale;
                var v = new N(N.Dot(d,right), N.Dot(d,up), N.Dot(d,front));
                if (!fruit && i is >= 349 and < 374) {
                    // Collapse the exporter's sub-micron open ring at the stalk.
                    v = new N(0, radius, 0);
                } else if (!fruit && i >= 498) {
                    // The loose root is trimmed for eating. Keep a small leafy grip.
                    float t = Max(0, v.Y - radius);
                    float shrink = 1 - .42f * Min(1, t / .017f);
                    v = new(v.X * shrink, v.Y - .68f * t, v.Z * shrink);
                } else if (!fruit && i >= 450) {
                    v.Y = Max(v.Y, -radius) + .29f * Min(0, v.Y + radius);
                }
                result.Points[i] = v; result.Tex[i] = map[j];
            }
            for (int i = 0; i < result.Faces.Length; ++i) {
                int j = indices[at + i];
                if (Owner(j) != id) throw new InvalidDataException("Harvest13 fruit triangles");
                result.Faces[i] = j < reverse ? j - start : j - reverse + main;
            }
            return result;
        }
    }

    private sealed class Piece(int count, int triangles, bool berry, float radius) {
        internal readonly N[] Points = new N[count];
        internal readonly Vector2[] Tex = new Vector2[count];
        internal readonly int[] Faces = new int[triangles * 3];

        internal void InBag(Surface bag, bool right) {
            int offset = bag.Count;
            var turn = System.Numerics.Quaternion.CreateFromYawPitchRoll(right ? -.55f : .39f, right ? .35f : -.41f, right ? -.24f : .29f);
            var center = right ? new N(.018f, -.0015f, .004f) : new N(-.018f, -.006f, -.004f);
            for (int i = 0; i < Points.Length; ++i) bag.Add(N.Transform(Points[i], turn) + center, Tex[i]);
            for (int i = 0; i < Faces.Length; i += 3) bag.Face(offset + Faces[i], offset + Faces[i+1], offset + Faces[i+2]);
        }

        // Shallow curved incision, tilted to expose the flesh from the front. Tooth widths
        // are in metres so a larger grade does not get larger teeth.
        private float Cut(float x, float z, int stage) {
            float along = x + .23f*z + (stage == 1 ? .0017f : -.0021f);
            float ridge = Cos(760 * along + .32f * Sin(310 * along));
            return radius * (stage == 1 ? -.365f : .235f) + .495f*z + (stage == 1 ? .185f : -.155f)*x
                - (.21f*x*x + .14f*z*z)/radius + .00083f*ridge + .00032f*Sin(486*z - 74*x);
        }

        internal Surface Shape(int stage) {
            var mesh = new Surface(Points.Length + (stage == 0 ? 0 : 520));
            int body = berry ? 219 : 374;
            var map = new int[Points.Length];
            var distance = new float[body];
            for (int i = 0; i < Points.Length; ++i) {
                var p = Points[i];
                if (!berry && i == 373) { map[i] = -1; continue; }
                bool keep = stage == 0 || (i < body ? (distance[i] = p.Y - Cut(p.X,p.Z,stage)) >= 0 : berry || i >= 498);
                map[i] = keep ? mesh.Add(p, Tex[i]) : -1;
            }
            var crossings = new Dictionary<(int,int), int>(64);
            var rim = new List<N>(64);
            int Cross(int a, int b) {
                if (a > b) (a,b) = (b,a);
                if (crossings.TryGetValue((a,b), out int old)) return old;
                float t = distance[a] / (distance[a] - distance[b]);
                var v = N.Lerp(Points[a], Points[b], t);
                v.Y = Cut(v.X,v.Z,stage);
                int index = mesh.Add(v, new Vector2(Tex[a].x + (Tex[b].x-Tex[a].x)*t, Tex[a].y + (Tex[b].y-Tex[a].y)*t));
                crossings.Add((a,b), index); rim.Add(v);
                return index;
            }
            Span<int> poly = stackalloc int[4];
            for (int i = 0; i < Faces.Length; i += 3) {
                if (!berry && Faces[i+1] is >=349 and <374 && Faces[i+2] is >=349 and <374) continue;
                int n = 0;
                for (int j = 0; j < 3; ++j) {
                    int a = Faces[i+j], b = Faces[i+(j+1)%3];
                    if (map[a] >= 0) poly[n++] = map[a];
                    if ((map[a] < 0) != (map[b] < 0)) poly[n++] = Cross(a,b);
                }
                if (n >= 3) mesh.Face(poly[0],poly[1],poly[2]);
                if (n == 4) mesh.Face(poly[0],poly[2],poly[3]);
            }
            if (stage > 0) Close(mesh, rim, stage);
            return mesh;
        }

        private void Close(Surface mesh, List<N> rim, int stage) {
            rim.Sort((a,b) => Atan2(a.Z,a.X).CompareTo(Atan2(b.Z,b.X)));
            for (int i = rim.Count - 1; i >= 0; --i)
                if (N.DistanceSquared(rim[i],rim[(i+1)%rim.Count]) < 1e-13f) rim.RemoveAt(i);
            if (rim.Count < 12) throw new InvalidDataException("Harvest13 bite contour");
            // Use the unseeded ends of the fruit charts, not the seed rows. The root's
            // pale flesh comes from the white taproot chart. Duplicate only UV seams.
            Vector2 Chart(N p, int zone) {
                float x = p.X/radius, z = p.Z/radius;
                if (!berry) return new(.051f+.018f*x, .731f+.008f*z);
                return zone switch {
                    0 => new(.627f+.074f*x, .270f+.008f*z),
                    1 => new(.86f+.076f*x, .482f+.009f*z),
                    _ => new(.875f+.12f*x, .214f+.038f*z)
                };
            }
            int Ring(float fraction, int zone) {
                int first = mesh.Count;
                foreach (var v in rim) {
                    float x = v.X*fraction, z = v.Z*fraction;
                    if (berry) {
                        float a = Atan2(v.Z,v.X), w = 1-fraction;
                        float veins = 1 + w*w*(.26f*Sin(6*a+.43f)+.17f*Sin(11*a));
                        x *= (.72f+.28f*fraction)*veins;
                        z = z*veins + .11f*radius*w;
                    }
                    float depth = Min(1, (1-fraction)*8) * .00062f;
                    var p = new N(x, Cut(x,z,stage) + depth, z);
                    mesh.Add(p, Chart(p,zone));
                }
                return first;
            }
            void Join(int from, int to) {
                for (int j = 0; j < rim.Count; ++j) {
                    int k = (j+1) % rim.Count;
                    mesh.Face(to+j, from+j, from+k);
                    mesh.Face(to+j, from+k, to+k);
                }
            }
            int last = Ring(1,0);
            Join(last, Ring(.928f,0));
            last = Ring(.928f,1);
            for (int j = 1; j <= 4; ++j) {
                int next = Ring(.928f - .174f*j, 1);
                Join(last,next); last = next;
            }
            if (berry) last = Ring(.928f - .174f*4, 2);
            float cz = berry ? .11f*radius : 0;
            var center = new N(0, Cut(0,cz,stage) + .00062f, cz);
            int tip = mesh.Add(center, Chart(center,2));
            for (int i = 0; i < rim.Count; ++i) mesh.Face(tip,last+i,last+(i+1)%rim.Count);
        }
    }
}
