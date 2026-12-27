using System.Collections.Generic;
using SevenDays.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Cỏ mọc theo cụm thay cho lớp cỏ rải đều: các cụm dày (lá cao ở giữa, thấp dần ra mép) gom thành từng đám theo nhiễu Perlin,
    /// giữa các đám là nền trống. Chỉ mọc trên phần nền màu xanh của "Circular meadow" (lối đi màu cát bị bỏ qua),
    /// tránh vật có va chạm (nhà, đá, cỗ máy) và chừa quanh vật tương tác để không che đồ nhặt được.
    /// Lá cỏ dùng shader MeadowLit (màu đỉnh, alpha = độ cao để gió lay). Chạy lại được; seed cố định theo khu.
    /// Menu: SevenDays/Build/Cỏ theo cụm (BASE, A01).
    /// </summary>
    public static partial class GrassClumpBuilder
    {
        const string RootName = "Grass clumps", MeshFolder = "Assets/_Project/DawnLandscape/Meshes";
        const string MaterialPath = "Assets/_Project/GrassPrototype/Meadow.mat";
        const int Chunks = 8;

        static readonly Color Base = new Color(0.278f, 0.467f, 0.216f, 0f);
        static readonly Color Mid = new Color(0.505f, 0.649f, 0.276f, 0.48f);
        static readonly Color[] Tips =
        {
            new Color(0.656f, 0.771f, 0.316f, 1f),   // xanh non
            new Color(0.740f, 0.790f, 0.330f, 1f),   // ngả vàng
            new Color(0.560f, 0.740f, 0.360f, 1f),   // xanh mát
        };

        [MenuItem("SevenDays/Build/Cỏ theo cụm (BASE, A01)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var (id, seed) in new[] { ("BASE", 41), ("A01", 73) })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/_Project/Scenes/Area_{id}.unity", OpenSceneMode.Single);
                Build(scene, id, seed);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        public static void Build(Scene scene, string areaId, int seed, System.Func<Vector3, float> keep = null)
        {
            Physics.SyncTransforms();
            var art = Root(scene, "Dawn Landscape");
            var decor = Root(scene, "Decor");
            var holder = art != null ? art : Root(scene, "Environment");
            if (holder == null) { Debug.LogError("[GrassClumpBuilder] Scene thiếu Dawn Landscape/Environment: " + scene.name); return; }

            // Lớp cỏ rải đều cũ: lưới "Low grass i-j" và bản dựng trước của chính công cụ này.
            var doomed = new List<GameObject>();
            foreach (Transform t in holder) if (t.name.StartsWith("Low grass") || t.name == RootName) doomed.Add(t.gameObject);
            foreach (var go in doomed) Object.DestroyImmediate(go);

            var meadow = Meadow.Find(holder);
            float radius = meadow != null ? meadow.Radius - 1.5f : 22f;
            var avoid = AvoidPoints(scene);
            var rng = new System.Random(seed);
            float Next() => (float)rng.NextDouble();
            float ox = seed * 3.17f, oz = seed * 1.91f;

            // Tâm cụm: lưới 2,2 m xê dịch ngẫu nhiên; giữ lại theo nhiễu Perlin nên cụm gom thành đám.
            var clumps = new List<(Vector3 c, float r, float h, Color tip)>();
            // Khu nhỏ (căn cứ thu gọn): lưới dày hơn, ngưỡng thấp hơn để không trơ đất; khu lớn giữ như cũ.
            bool small = radius < 18f;
            float step = small ? 1.6f : 2.2f;
            float minPatch = small ? 0.30f : 0.40f, slope = small ? 3.2f : 2.4f, bias = small ? 0.27f : 0.35f;
            for (float x = -radius; x <= radius; x += step)
                for (float z = -radius; z <= radius; z += step)
                {
                    var c = new Vector3(x + (Next() - 0.5f) * step, 0f, z + (Next() - 0.5f) * step);
                    if (c.x * c.x + c.z * c.z > radius * radius) continue;
                    float patch = Mathf.PerlinNoise(ox + c.x * 0.09f, oz + c.z * 0.09f);
                    if (patch < minPatch || Next() > (patch - bias) * slope) continue;
                    if (!Ground(c, meadow, avoid, out _)) continue;
                    float r = Mathf.Lerp(0.7f, 2.0f, Next()) * Mathf.Lerp(0.8f, 1.25f, patch);
                    float h = Mathf.Lerp(0.26f, 0.46f, Next());
                    clumps.Add((c, r, h, Tips[rng.Next(Tips.Length)]));
                }
            // Vài búi nhỏ lẻ để chuyển tiếp giữa đám cỏ và nền trống.
            for (int i = 0; i < clumps.Count / 2; i++)
            {
                float a = Next() * Mathf.PI * 2f, d = Mathf.Sqrt(Next()) * radius;
                var c = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                if (Ground(c, meadow, avoid, out _)) clumps.Add((c, Mathf.Lerp(0.25f, 0.45f, Next()), Mathf.Lerp(0.16f, 0.26f, Next()), Tips[rng.Next(Tips.Length)]));
            }

            // Lá cỏ, chia theo ô để mỗi lưới nhỏ (culling tốt hơn).
            var chunks = new Dictionary<(int, int), Blades>();
            float cell = radius * 2f / Chunks;
            int blades = 0;
            foreach (var (c, r, h, tip) in clumps)
            {
                // mặt nạ nhiễu tần số cao chồng lên tần số thấp: đám cỏ không đều nhau
                float detail = Mathf.Lerp(0.55f, 1.35f, Mathf.PerlinNoise(c.x * 0.23f + ox, c.z * 0.23f - oz));
                int count = Mathf.RoundToInt(230f * Mathf.PI * r * r * 0.55f * detail);
                for (int i = 0; i < count; i++)
                {
                    float a = Next() * Mathf.PI * 2f, d = Mathf.Sqrt(Next()) * r;
                    float k = d / r;
                    if (Next() > 1f - 0.6f * k * k) continue;   // thưa dần ra mép
                    var p = c + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    if (!Ground(p, meadow, avoid, out float y)) continue;
                    if (keep != null && Next() > keep(p)) continue;   // thưa gần đường, cửa nhà, quảng trường
                    p.y = y;
                    float height = h * (1f - 0.55f * k * k) * Mathf.Lerp(0.75f, 1.1f, Next());
                    var key = (Mathf.Clamp((int)((p.x + radius) / cell), 0, Chunks - 1), Mathf.Clamp((int)((p.z + radius) / cell), 0, Chunks - 1));
                    if (!chunks.TryGetValue(key, out var b)) chunks[key] = b = new Blades();
                    b.Add(p, height, Mathf.Lerp(0.03f, 0.055f, Next()), Next() * 360f, Mathf.Lerp(0.1f, 0.45f, Next()), Color.Lerp(tip, Tips[0], Next() * 0.3f));
                    blades++;
                }
            }

            var root = new GameObject(RootName).transform;
            root.SetParent(holder, false);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            foreach (var kv in chunks)
            {
                var name = $"{RootName} {kv.Key.Item1}-{kv.Key.Item2}";
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(areaId + name, kv.Value.ToMesh(name));
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = true;
            }

            // Búi cỏ PropFoundry cũ (rải đều) dời vào giữa các cụm lớn; thừa thì bỏ.
            int moved = 0, removed = 0;
            if (decor != null)
            {
                var tufts = new List<Transform>();
                foreach (Transform t in decor) if (t.name.StartsWith("PF_Grass")) tufts.Add(t);
                var big = clumps.FindAll(x => x.r > 0.9f);
                for (int i = 0; i < tufts.Count; i++)
                {
                    if (i < big.Count && i % 2 == 0 && Ground(big[i].c, meadow, avoid, out float y))
                    {
                        tufts[i].position = new Vector3(big[i].c.x + (Next() - 0.5f) * 0.4f, y, big[i].c.z + (Next() - 0.5f) * 0.4f);
                        moved++;
                    }
                    else { Object.DestroyImmediate(tufts[i].gameObject); removed++; }
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[GrassClumpBuilder] {areaId}: {clumps.Count} cụm, {blades} lá cỏ, {chunks.Count} lưới; búi PropFoundry dời {moved}, bỏ {removed}.");
        }

        // ---------- chỗ được mọc ----------

        /// <summary>Có mọc được ở p không, và độ cao mặt nền ở đó.</summary>
        static bool Ground(Vector3 p, Meadow meadow, List<Vector3> avoid, out float y)
        {
            y = 0f;
            if (meadow != null && !meadow.IsGrass(p, out y)) return false;
            foreach (var a in avoid) if ((a.x - p.x) * (a.x - p.x) + (a.z - p.z) * (a.z - p.z) < 1.1f * 1.1f) return false;
            if (Physics.Raycast(new Vector3(p.x, 20f, p.z), Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                string n = hit.collider.name;
                bool ground = n == "Floor" || n.StartsWith("NgoaiO");   // sàn và bãi cỏ ẩn (chỉ có va chạm)
                if (!ground && hit.point.y > y + 0.1f) return false;     // nhà, đá, cỗ máy, bệ...
                if (meadow == null) y = hit.point.y;
            }
            return true;
        }

        /// <summary>Vật tương tác, NPC, anchor, cổng: chừa trống quanh chúng.</summary>
        static List<Vector3> AvoidPoints(Scene scene)
        {
            var list = new List<Vector3>();
            int mask = LayerMask.GetMask(GameLayers.Interactable, GameLayers.Npc, GameLayers.Anchor, GameLayers.Portal);
            foreach (var r in scene.GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                    if ((mask & (1 << t.gameObject.layer)) != 0) list.Add(t.position);
            return list;
        }

        /// <summary>Lưới nền cỏ: màu đỉnh cho biết cỏ (xanh) hay lối đi (cát), độ cao nội suy song tuyến.</summary>
        sealed class Meadow
        {
            Vector3[] _v; Color[] _c; int _n; float _x0, _z0, _step;
            public float Radius;

            public static Meadow Find(Transform holder)
            {
                foreach (Transform t in holder)
                {
                    if (!t.name.ToLowerInvariant().Contains("meadow")) continue;
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var m = mf.sharedMesh;
                    int n = Mathf.RoundToInt(Mathf.Sqrt(m.vertexCount));
                    if (n * n != m.vertexCount || m.colors.Length != m.vertexCount) continue;
                    var v = m.vertices;
                    for (int i = 0; i < v.Length; i++) v[i] = t.TransformPoint(v[i]);
                    return new Meadow { _v = v, _c = m.colors, _n = n, _x0 = v[0].x, _z0 = v[0].z, _step = v[1].x - v[0].x, Radius = Mathf.Abs(v[0].x) };
                }
                return null;
            }

            public bool IsGrass(Vector3 p, out float y)
            {
                y = 0f;
                float fx = (p.x - _x0) / _step, fz = (p.z - _z0) / _step;
                int ix = Mathf.FloorToInt(fx), iz = Mathf.FloorToInt(fz);
                if (ix < 0 || iz < 0 || ix >= _n - 1 || iz >= _n - 1) return false;
                float tx = fx - ix, tz = fz - iz;
                int a = iz * _n + ix, b = a + 1, c = a + _n, d = c + 1;
                y = Mathf.Lerp(Mathf.Lerp(_v[a].y, _v[b].y, tx), Mathf.Lerp(_v[c].y, _v[d].y, tx), tz);
                // Cả bốn góc đều phải là cỏ: mép lối đi giữ sạch.
                foreach (int i in new[] { a, b, c, d }) if (_c[i].g < _c[i].r + 0.06f) return false;
                return true;
            }
        }

        // ---------- lưới lá cỏ ----------

        sealed class Blades
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();

            /// <summary>Một lá: 2 đỉnh gốc, 2 đỉnh giữa, 1 đỉnh ngọn, nghiêng theo hướng yaw.</summary>
            public void Add(Vector3 p, float h, float w, float yaw, float lean, Color tip)
            {
                var rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 side = rot * Vector3.right, fwd = rot * Vector3.forward;
                int s = _v.Count;
                _v.Add(p - side * w * 0.5f); _v.Add(p + side * w * 0.5f);
                var mid = p + Vector3.up * h * 0.5f + fwd * lean * h * 0.25f;
                _v.Add(mid - side * w * 0.35f); _v.Add(mid + side * w * 0.35f);
                _v.Add(p + Vector3.up * h + fwd * lean * h * 0.8f);
                _c.Add(Base); _c.Add(Base);
                var m = Color.Lerp(Mid, tip, 0.25f); m.a = Mid.a;
                _c.Add(m); _c.Add(m);
                _c.Add(tip);
                _t.Add(s); _t.Add(s + 2); _t.Add(s + 1);
                _t.Add(s + 1); _t.Add(s + 2); _t.Add(s + 3);
                _t.Add(s + 2); _t.Add(s + 4); _t.Add(s + 3);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(_v); m.SetColors(_c); m.SetTriangles(_t, 0);
                var n = new Vector3[_v.Count];
                for (int i = 0; i < n.Length; i++) n[i] = Vector3.up;   // pháp tuyến hướng lên như lớp cỏ cũ: sáng đều
                m.normals = n;
                m.RecalculateBounds();
                return m;
            }
        }

        static Mesh SaveMesh(string name, Mesh built)
        {
            string path = MeshFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(built, path); return built; }
            existing.Clear();
            existing.indexFormat = built.indexFormat;
            existing.SetVertices(built.vertices); existing.SetColors(built.colors); existing.SetNormals(built.normals);
            existing.SetTriangles(built.triangles, 0);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(built);
            return existing;
        }

        static Transform Root(Scene scene, string name)
        {
            foreach (var r in scene.GetRootGameObjects()) if (r.name == name) return r.transform;
            return null;
        }
    }
}
