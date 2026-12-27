using System.Collections.Generic;
using System.Linq;
using SevenDays.Core;
using SevenDays.Presentation.Repair;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Hai việc trên scene, chạy lại bao nhiêu lần cũng được:
    /// 1. Khối chặn camera theo đúng hình nhà, cây, cổng, cỗ máy (layer CameraBlock), để camera dừng trước chúng thay vì phải ẩn chúng.
    ///    Thêm hoặc đổi nhà, cây thì chạy lại menu này.
    /// 2. Cỗ máy ở căn cứ: tách hộp dây khỏi bàn điều khiển (dây đã sửa sẵn nên luôn dùng hình lành) và khối va chạm khớp hình đang thấy.
    /// Chỉ cắt lưới có sẵn, không tạo mô hình mới.
    /// </summary>
    public static class CollisionShapeBuilder
    {
        const string BlockName = "CameraBlock", SolidName = "Khối va chạm", WiresName = "Installed_M03_Wires";
        const string Folder = "Assets/_Project/ClockworkStages/";

        [MenuItem("SevenDays/Build/Khối chặn camera và va chạm cỗ máy (BASE, A01)")]
        public static void BuildAll()
        {
            EnsureLayer();
            foreach (var name in new[] { "Area_BASE", "Area_A01" })
            {
                string path = "Assets/_Project/Scenes/" + name + ".unity";
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                if (name == "Area_BASE") Machine(scene);
                int n = Blocks(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (opened) EditorSceneManager.CloseScene(scene, true);
                Debug.Log($"[Va chạm] {name}: {n} khối chặn camera.");
            }
            AssetDatabase.SaveAssets();
        }

        static void EnsureLayer()
        {
            const int slot = 14;
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var p = tags.FindProperty("layers").GetArrayElementAtIndex(slot);
            if (p.stringValue != GameLayers.CameraBlock)
            {
                if (!string.IsNullOrEmpty(p.stringValue)) throw new System.Exception("Layer 14 đang dùng cho " + p.stringValue);
                p.stringValue = GameLayers.CameraBlock;
                tags.ApplyModifiedPropertiesWithoutUndo();
            }
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(slot, i, true);
        }

        static IEnumerable<T> All<T>(Scene s) where T : Component => s.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));

        // ---------- khối chặn camera ----------

        static int Blocks(Scene scene)
        {
            foreach (var old in All<MeshCollider>(scene).Where(c => c.name == BlockName).ToArray()) Object.DestroyImmediate(old.gameObject);
            int made = 0;
            foreach (var r in All<MeshRenderer>(scene).ToArray())
            {
                if (!r.enabled || r.gameObject.layer == 5) continue;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                if (mesh == null || mesh.name.Contains("Grass") || mesh.name.Contains("meadow")) continue;
                if (mesh.name.Contains("Portal")) continue;   // cổng rỗng giữa: nhân vật đi xuyên qua, camera cũng lướt qua
                if (r.sharedMaterial == null || r.sharedMaterial.renderQueue > 2450) continue;
                var b = r.bounds; float wide = Mathf.Max(b.size.x, b.size.z), thin = Mathf.Min(b.size.x, b.size.z);
                // Camera cao hơn 1,4 m: vật thấp không chạm tới; cột, biển mảnh chỉ lướt qua khung hình nên bỏ qua.
                bool stage = r.GetComponentInParent<MachineStages>(true) != null;
                if (wide > 16f || (!stage && (b.size.y < 2.6f || thin < 1.2f)) || (stage && b.size.y < 1.2f)) continue;
                if (stage && r.name != "Distance") continue;
                var lods = r.GetComponentInParent<LODGroup>(true);
                if (lods != null) { var levels = lods.GetLODs(); if (levels.Length > 0 && !levels[levels.Length - 1].renderers.Contains(r)) continue; }
                // bản lưới nhẹ cùng hình, nếu có
                if (mesh.name.EndsWith("_Near"))
                    mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/HybridMeshes/" + mesh.name.Substring(0, mesh.name.Length - 5) + "_Far.asset") ?? mesh;
                var go = new GameObject(BlockName) { layer = LayerMask.NameToLayer(GameLayers.CameraBlock) };
                go.transform.SetParent(r.transform, false);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                made++;
            }
            return made;
        }

        // ---------- cỗ máy ----------

        static void Machine(Scene scene)
        {
            var s = All<MachineStages>(scene).Single();
            foreach (var old in s.GetComponentsInChildren<Transform>(true).Where(t => t.name == SolidName || t.name == WiresName).ToArray())
                if (old != null) Object.DestroyImmediate(old.gameObject);

            // Hộp dây (đã sửa sẵn) đứng riêng khỏi bàn điều khiển.
            var wires = Object.Instantiate(s.restored[1], s.transform);
            wires.name = WiresName;
            for (int k = 0; k < 2; k++)
            {
                string level = k == 0 ? "Near" : "Far", child = k == 0 ? "Detail" : "Distance";
                SetMesh(s.damaged[1], child, Cut("Damaged_M05_Controls_" + level, "Damaged_M05_Console_" + level, false));
                SetMesh(s.restored[1], child, Cut("Restored_M05_Controls_" + level, "Restored_M05_Console_" + level, false));
                SetMesh(wires, child, Cut("Restored_M05_Controls_" + level, "Restored_M03_Wires_" + level, true));
            }

            // Khối va chạm: hình chiếu lồi của phần cao hơn bậc chân, dựng thẳng đứng nên nhân vật trượt êm quanh máy.
            foreach (var g in new[] { s.damaged[0], s.damaged[1], s.damaged[2], s.restored[0], s.restored[1], s.restored[2], wires }) Solid(g);
            // Khe giữa các bộ phận hẹp hơn người: chắn ngang hai lan can để không lách được vào khoảng kín phía sau.
            var bar = new GameObject(SolidName) { layer = LayerMask.NameToLayer(GameLayers.WorldGeometry) };
            bar.transform.SetParent(s.transform, false);
            var box = bar.AddComponent<BoxCollider>(); box.center = new Vector3(0f, .75f, -1.55f); box.size = new Vector3(5.1f, 1.1f, .3f);
            foreach (var c in s.transform.parent.GetComponentsInChildren<BoxCollider>(true))
                if (!c.isTrigger && new[] { "Part_M01", "Part_M02", "Part_M03", "Part_M05" }.Any(p => c.name.StartsWith(p))) c.enabled = false;   // khớp mô hình cũ đã ẩn

            s.Show(0);
            wires.SetActive(true);
        }

        static void SetMesh(GameObject group, string child, Mesh m) => group.transform.Find(child).GetComponent<MeshFilter>().sharedMesh = m;

        static bool IsWire(Vector3 c) => (c.x > -.93f && c.z < -1.6f) || c.z < -2.12f;

        static Mesh Cut(string from, string to, bool wires)
        {
            var src = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + from + ".asset");
            var v = src.vertices; var tr = src.triangles;
            var keep = new List<int>();
            for (int i = 0; i < tr.Length; i += 3)
                if (IsWire((v[tr[i]] + v[tr[i + 1]] + v[tr[i + 2]]) / 3f) == wires) { keep.Add(tr[i]); keep.Add(tr[i + 1]); keep.Add(tr[i + 2]); }
            var used = keep.Distinct().ToArray();
            var map = new Dictionary<int, int>(); for (int i = 0; i < used.Length; i++) map[used[i]] = i;
            var n = src.normals; var uv = src.uv; var tan = src.tangents;
            var m = Asset(to);
            m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(used.Select(i => v[i]).ToList());
            m.SetNormals(used.Select(i => n[i]).ToList());
            m.SetUVs(0, used.Select(i => uv[i]).ToList());
            if (tan.Length == v.Length) m.SetTangents(used.Select(i => tan[i]).ToList());
            m.SetTriangles(keep.Select(i => map[i]).ToList(), 0);
            m.RecalculateBounds();
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh Asset(string name)
        {
            string path = Folder + name + ".asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) { m.Clear(); return m; }
            m = new Mesh { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void Solid(GameObject group)
        {
            const float floor = .2f, low = .45f;
            var points = group.transform.Find("Detail").GetComponent<MeshFilter>().sharedMesh.vertices.Where(p => p.y > low && p.y < 1.4f).ToArray();
            if (points.Length < 3) return;
            float top = points.Max(p => p.y);
            var hull = Hull(points.Select(p => new Vector2(p.x, p.z)).ToList());
            var v = new List<Vector3>(); var t = new List<int>(); int n = hull.Count;
            foreach (var h in hull) v.Add(new Vector3(h.x, floor, h.y));
            foreach (var h in hull) v.Add(new Vector3(h.x, top, h.y));
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; t.AddRange(new[] { i, i + n, j, j, i + n, j + n }); }
            for (int i = 1; i < n - 1; i++) { t.AddRange(new[] { n, n + i + 1, n + i }); t.AddRange(new[] { 0, i, i + 1 }); }
            var m = Asset("VaCham_" + group.name);
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            EditorUtility.SetDirty(m);
            var go = new GameObject(SolidName) { layer = LayerMask.NameToLayer(GameLayers.WorldGeometry) };
            go.transform.SetParent(group.transform, false);
            var c = go.AddComponent<MeshCollider>(); c.convex = true; c.sharedMesh = m;
        }

        /// <summary>Bao lồi 2D, bỏ bớt đỉnh sát nhau (dưới 6 cm) để va chạm gọn.</summary>
        static List<Vector2> Hull(List<Vector2> p)
        {
            p = p.OrderBy(a => a.x).ThenBy(a => a.y).ToList();
            float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                foreach (var q in p)
                {
                    while (h.Count >= start + 2 && Cross(h[h.Count - 2], h[h.Count - 1], q) <= 0f) h.RemoveAt(h.Count - 1);
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
                p.Reverse();
            }
            var slim = new List<Vector2>();
            foreach (var q in h) if (slim.Count == 0 || Vector2.Distance(slim[slim.Count - 1], q) > .06f) slim.Add(q);
            return slim;
        }
    }
}
