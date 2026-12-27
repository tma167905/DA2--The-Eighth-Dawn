using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Hoa dại mọc xen trong các đám cỏ: mỗi cụm vài bông cùng màu, đặt đúng vào gốc các lá cỏ đang có nên không có bông nào
    /// lẻ ngoài nền trống, trên lối đi hay sát vật tương tác. Không sửa lưới cỏ; dựng lại cỏ xong thì chạy lại menu này.
    /// Menu: SevenDays/Build/Hoa dại (BASE, A01).
    /// </summary>
    public static partial class GrassClumpBuilder
    {
        const string FlowerRoot = "Wildflowers";
        const float DriftGap = 2.1f;    // khoảng cách tối thiểu giữa hai cụm hoa (m): tăng số thì thưa hơn
        const int DenseBlades = 14;     // số lá cỏ tối thiểu trong ô 0,5 m để coi là giữa đám cỏ

        static readonly Color[] Petals =
        {
            new Color(0.99f, 0.98f, 0.93f), new Color(0.99f, 0.98f, 0.93f),   // cúc trắng, gặp nhiều nhất
            new Color(1.00f, 0.62f, 0.78f), new Color(1.00f, 0.48f, 0.68f),   // hồng
            new Color(0.74f, 0.60f, 1.00f),                                   // tím nhạt
            new Color(1.00f, 0.84f, 0.34f),                                   // vàng
        };

        [MenuItem("SevenDays/Build/Hoa dại (BASE, A01)")]
        public static void BuildFlowersMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string back = SceneManager.GetActiveScene().path;
            foreach (var (id, seed) in new[] { ("BASE", 141), ("A01", 173) })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/_Project/Scenes/Area_{id}.unity", OpenSceneMode.Single);
                BuildFlowers(scene, id, seed);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
        }

        public static void BuildFlowers(Scene scene, string areaId, int seed)
        {
            Physics.SyncTransforms();
            var holder = Root(scene, "Dawn Landscape");
            var meadow = holder != null ? Meadow.Find(holder) : null;
            if (meadow == null) { Debug.LogError("[Wildflowers] Scene thiếu bãi cỏ: " + scene.name); return; }
            var old = holder.Find(FlowerRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // Gốc của mọi lá cỏ đang có (đỉnh có alpha 0), gom theo ô 0,5 m để biết chỗ nào cỏ dày.
            var grass = holder.Find(RootName);
            if (grass == null) { Debug.LogError("[Wildflowers] Chưa có cỏ, hãy chạy menu Cỏ theo cụm trước: " + scene.name); return; }
            var patches = new Dictionary<Vector2Int, List<Vector3>>();
            foreach (var mf in grass.GetComponentsInChildren<MeshFilter>())
            {
                var v = mf.sharedMesh.vertices; var c = mf.sharedMesh.colors;
                for (int i = 0; i + 4 < v.Length; i += 5)   // mỗi lá 5 đỉnh, hai đỉnh đầu là gốc
                {
                    if (c[i].a > 0.01f) continue;
                    var p = mf.transform.TransformPoint((v[i] + v[i + 1]) * 0.5f);
                    var key = PatchKey(p);
                    if (!patches.TryGetValue(key, out var list)) patches[key] = list = new List<Vector3>();
                    list.Add(p);
                }
            }
            var dense = new List<Vector2Int>();
            foreach (var kv in patches) if (kv.Value.Count >= DenseBlades) dense.Add(kv.Key);
            dense.Sort((x, y) => x.x != y.x ? x.x.CompareTo(y.x) : x.y.CompareTo(y.y));   // thứ tự cố định để seed cho cùng kết quả

            float radius = meadow.Radius - 1.5f;
            var rng = new System.Random(seed);
            float Next() => (float)rng.NextDouble();
            for (int i = dense.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (dense[i], dense[j]) = (dense[j], dense[i]); }

            const int cells = 4;
            float cell = radius * 2f / cells;
            var chunks = new Dictionary<(int, int), Flowers>();
            var centers = new List<Vector3>();
            int count = 0;
            foreach (var home in dense)
            {
                var center = patches[home][rng.Next(patches[home].Count)];
                bool crowded = false;
                foreach (var o in centers) if ((o - center).sqrMagnitude < DriftGap * DriftGap) { crowded = true; break; }
                if (crowded) continue;
                centers.Add(center);

                // Chỗ trồng: chỉ những gốc cỏ trong bán kính cụm.
                float r = Mathf.Lerp(0.6f, 1.15f, Next());
                var spots = new List<Vector3>();
                for (int x = -3; x <= 3; x++)
                    for (int z = -3; z <= 3; z++)
                        if (patches.TryGetValue(home + new Vector2Int(x, z), out var near))
                            foreach (var p in near) if ((p - center).sqrMagnitude < r * r) spots.Add(p);

                var petal = Petals[rng.Next(Petals.Length)];
                var planted = new List<Vector3>();
                int want = 8 + rng.Next(8);
                for (int tries = 0; tries < 60 && planted.Count < want; tries++)
                {
                    var p = spots[rng.Next(spots.Count)];
                    bool close = false;
                    foreach (var o in planted) if ((o - p).sqrMagnitude < 0.16f * 0.16f) { close = true; break; }
                    if (close) continue;
                    planted.Add(p);
                    var key = (Mathf.Clamp((int)((p.x + radius) / cell), 0, cells - 1), Mathf.Clamp((int)((p.z + radius) / cell), 0, cells - 1));
                    if (!chunks.TryGetValue(key, out var f)) chunks[key] = f = new Flowers();
                    // Cao hơn ngọn cỏ một chút (cỏ cao tối đa khoảng 0,5 m) để bông không bị che.
                    f.Add(p, Mathf.Lerp(0.34f, 0.52f, Next()), Mathf.Lerp(0.075f, 0.115f, Next()), Next() * 360f, Mathf.Lerp(8f, 34f, Next()),
                        Next() < 0.85f ? petal : Petals[0], 6 + rng.Next(3));
                    count++;
                }
            }

            // Bản dựng trước có thể phủ nhiều ô hơn: bỏ lưới hoa không còn dùng.
            foreach (var guid in AssetDatabase.FindAssets($"{areaId}{FlowerRoot} t:Mesh", new[] { MeshFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                bool used = false;
                foreach (var k in chunks.Keys) used |= path.EndsWith($"/{areaId}{FlowerRoot} {k.Item1}-{k.Item2}.asset");
                if (!used && path.StartsWith($"{MeshFolder}/{areaId}{FlowerRoot} ")) AssetDatabase.DeleteAsset(path);
            }

            var root = new GameObject(FlowerRoot).transform;
            root.SetParent(holder, false);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            foreach (var kv in chunks)
            {
                var name = $"{FlowerRoot} {kv.Key.Item1}-{kv.Key.Item2}";
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(areaId + name, kv.Value.ToMesh(name));
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[Wildflowers] {areaId}: {count} bông trong {centers.Count} cụm, {chunks.Count} lưới.");
        }

        /// <summary>Hàm thử một điểm có phải bãi cỏ (không phải lối đi), bán kính bãi cỏ và các vật tương tác cần chừa chỗ.</summary>
        public static System.Func<Vector3, bool> GrassTest(Scene scene, out float radius, out List<Vector3> avoid)
        {
            var holder = Root(scene, "Dawn Landscape");
            var meadow = holder != null ? Meadow.Find(holder) : null;
            radius = meadow != null ? meadow.Radius : 0f;
            avoid = AvoidPoints(scene);
            if (meadow == null) return null;
            return p => meadow.IsGrass(p, out _);
        }

        static Vector2Int PatchKey(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x * 2f), Mathf.FloorToInt(p.z * 2f));

        sealed class Flowers
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();

            int V(Vector3 p, Color c, float sway) { c.a = sway; _v.Add(p); _c.Add(c); return _v.Count - 1; }
            void T(int a, int b, int c) { _t.Add(a); _t.Add(b); _t.Add(c); }

            /// <summary>Một bông: cuống, một lá, vòng cánh nghiêng theo tilt và nhụy vàng. Khoảng 35 tam giác.</summary>
            public void Add(Vector3 p, float h, float r, float yaw, float tilt, Color petal, int petals)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 side = turn * Vector3.right, top = p + Vector3.up * h;
                int a = V(p - side * 0.008f, Base, 0f), b = V(p + side * 0.008f, Base, 0f);
                int c = V(top - side * 0.006f, Mid, 0.8f), d = V(top + side * 0.006f, Mid, 0.8f);
                T(a, c, b); T(b, c, d);
                T(V(p + Vector3.up * h * 0.25f, Mid, 0.25f), V(p + Vector3.up * h * 0.62f + side * 0.075f, Tips[2], 0.55f), V(p + Vector3.up * h * 0.42f + side * 0.02f, Mid, 0.4f));

                var face = turn * Quaternion.Euler(tilt, 0f, 0f);
                var inner = Color.Lerp(petal, new Color(0.98f, 0.80f, 0.45f), 0.25f);
                var heart = new Color(0.98f, 0.74f, 0.22f);
                for (int i = 0; i < petals; i++)
                {
                    float g = i * Mathf.PI * 2f / petals, w = Mathf.PI / petals * 0.92f;
                    Vector3 At(float ang, float dist, float lift) => top + face * new Vector3(Mathf.Cos(ang) * dist, lift, Mathf.Sin(ang) * dist);
                    int m = V(At(g, r * 0.12f, 0f), inner, 0.85f), l = V(At(g - w, r * 0.68f, r * 0.10f), petal, 0.9f);
                    int q = V(At(g + w, r * 0.68f, r * 0.10f), petal, 0.9f), o1 = V(At(g - w * 0.55f, r * 0.97f, r * 0.05f), petal, 0.95f), o2 = V(At(g + w * 0.55f, r * 0.97f, r * 0.05f), petal, 0.95f);
                    T(m, l, q); T(l, o1, q); T(q, o1, o2);   // đầu cánh tròn
                }
                int hub = V(top + face * new Vector3(0f, r * 0.24f, 0f), heart, 0.9f), first = _v.Count;
                for (int i = 0; i < 6; i++) { float g = i * Mathf.PI / 3f; V(top + face * new Vector3(Mathf.Cos(g) * r * 0.27f, r * 0.08f, Mathf.Sin(g) * r * 0.27f), heart, 0.9f); }
                for (int i = 0; i < 6; i++) T(hub, first + i, first + (i + 1) % 6);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(_v); m.SetColors(_c); m.SetTriangles(_t, 0);
                var n = new Vector3[_v.Count];
                for (int i = 0; i < n.Length; i++) n[i] = Vector3.up;
                m.normals = n;
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
