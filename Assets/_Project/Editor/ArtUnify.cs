using System.Collections.Generic;
using System.IO;
using SevenDays.EditorTools.Layout;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Đưa đồ PropFoundry (góc cạnh, màu lạnh) về cùng phong cách với bộ mô hình chính, gắn hậu kỳ nhẹ cho camera,
    /// và tạo thư viện prefab module. Chạy lại được; vật gameplay, va chạm và ID giữ nguyên.
    /// </summary>
    public static class ArtUnify
    {
        const string Hybrid = "Assets/_Project/HybridMeshes/", Mats = "Assets/_Project/DawnLandscape/", Stages = "Assets/_Project/ClockworkStages/";
        const string BushId = "SM_ENV_04_Bush_Daisies", BushChild = "Hình bụi hoa";
        const string ProfilePath = "Assets/_Project/Art/Materials/VOL_Dawn.asset", VolumeName = "Màu hậu kỳ";
        const string ModuleFolder = "Assets/_Project/Prefabs/Modules";

        // ---------- đồng nhất trong scene ----------

        [MenuItem("SevenDays/Build/Đồng nhất đồ họa (bụi cây, màu, hậu kỳ)")]
        public static void UnifyMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string back = SceneManager.GetActiveScene().path;
            // Đá PropFoundry xám trung tính, đá bộ chính xám ngả tím ấm; đồ máy bóng hơn mọi vật khác.
            Tint("MAT_PF_Rock", new Color(0.93f, 0.88f, 0.92f)); Tint("MAT_PF_Boulder", new Color(0.93f, 0.88f, 0.92f)); Tint("MAT_PF_RockCluster", new Color(0.93f, 0.88f, 0.92f));
            foreach (var n in new[] { "SM_Block_Machine", "SM_Machine" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(Stages + n + ".mat");
                if (m != null) { m.SetFloat("_Smoothness", 0.12f); EditorUtility.SetDirty(m); }
            }
            foreach (var id in new[] { "BASE", "A01" })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/_Project/Scenes/Area_{id}.unity", OpenSceneMode.Single);
                Debug.Log($"[ArtUnify] {id}: {Bushes(scene)} bụi cây đổi hình; {ArrangeTrees(scene, id)}.");
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            var persistent = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Persistent.unity", OpenSceneMode.Single);
            PostProcessing(persistent);
            EditorSceneManager.MarkSceneDirty(persistent); EditorSceneManager.SaveScene(persistent);
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
        }

        static void Tint(string name, Color c)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:Material"))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m == null || m.name != name) continue;
                m.SetColor("_BaseColor", c); EditorUtility.SetDirty(m);
            }
        }

        /// <summary>Tắt hình bụi góc cạnh, đặt mẫu bụi hoa cùng kích thước và cùng chỗ làm con của nó.</summary>
        public static int Bushes(Scene scene)
        {
            var far = AssetDatabase.LoadAssetAtPath<Mesh>(Hybrid + BushId + "_Far.asset");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Mats + BushId + ".mat");
            if (far == null || mat == null) { Debug.LogError("[ArtUnify] Thiếu mẫu " + BushId); return 0; }
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r == null || r.sharedMaterial == null || r.sharedMaterial.name != "MAT_PF_Bush") continue;
                    var old = r.transform.Find(BushChild);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    var b = r.bounds;
                    r.enabled = false;
                    var go = new GameObject(BushChild);
                    SceneManager.MoveGameObjectToScene(go, scene);
                    // Mẫu gốc cao và dẹt như một bức bình phong: ghép ba tấm xoay lệch 60° thành bụi tròn, nhìn phía nào cũng kín.
                    // Dùng lưới nhẹ cho cả ba tấm; cao bằng bụi cũ để quả mọng đặt trên bụi vẫn chạm lá.
                    var s = far.bounds.size; var mid = far.bounds.center;
                    float width = (b.size.x + b.size.z) * 0.5f;
                    go.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                    var parts = new Renderer[3];
                    for (int i = 0; i < 3; i++)
                    {
                        var part = new GameObject("Tấm " + (i + 1));
                        part.transform.SetParent(go.transform, false);
                        part.transform.localScale = new Vector3(width / s.x, width * 0.42f / s.y, b.size.y * (1.06f - 0.06f * i) / s.z);
                        part.transform.localRotation = Quaternion.Euler(0f, count * 37f + i * 60f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                        var c = go.transform.InverseTransformPoint(part.transform.TransformPoint(mid));
                        part.transform.localPosition = new Vector3(-c.x, b.size.y * 0.5f - c.y, -c.z);
                        part.AddComponent<MeshFilter>().sharedMesh = far;
                        parts[i] = part.AddComponent<MeshRenderer>();
                        parts[i].sharedMaterial = mat;
                    }
                    var lod = go.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.012f, parts) }); lod.RecalculateBounds();
                    go.transform.SetParent(r.transform, true);
                    count++;
                }
            return count;
        }

        // Cây thừa ở căn cứ (x, z): che hai bên và sau cỗ máy, chắn lối cổng, hoặc đứng chen với cây khác.
        static readonly Vector2[] ExtraBaseTrees =
        {
            new Vector2(-6.9f, 8.6f), new Vector2(5.8f, 7.0f), new Vector2(0.8f, 11.5f), new Vector2(8.8f, 5.0f),
            new Vector2(5.4f, -7.2f), new Vector2(-8.4f, -5.6f), new Vector2(-11.8f, 5.7f),
        };

        // Cây thừa ở làng: chồng tán lên cây khác, che mặt nhà, hoặc đứng ngoài rìa.
        static readonly Vector2[] ExtraVillageTrees =
        {
            new Vector2(-24.9f, 11.0f), new Vector2(-25.4f, 10.9f), new Vector2(-26.4f, 18.1f), new Vector2(-29.7f, 20.7f),
            new Vector2(-23.1f, 15.5f), new Vector2(10.4f, 9.2f), new Vector2(13.5f, 4.8f), new Vector2(14.6f, 6.4f),
            new Vector2(10.8f, 7.9f), new Vector2(36.4f, -6.4f), new Vector2(35.6f, -10.6f), new Vector2(32.9f, -15.6f),
            new Vector2(-6.2f, -35.9f), new Vector2(-1.1f, -37.1f), new Vector2(-11.6f, -33.8f), new Vector2(10.4f, -18.3f),
            new Vector2(-5.5f, -0.3f), new Vector2(-0.7f, 36.7f), new Vector2(29.7f, 21.8f), new Vector2(-28.4f, -16.6f),
        };

        /// <summary>
        /// Bỏ cây thừa rồi kéo mọi cây có tán vượt mép bãi cỏ vào trong. Khối va chạm (các vật "… body" đứng liền sau cây) đi theo cây;
        /// phần nối ra vách được dựng lại theo chỗ mới.
        /// </summary>
        public static string ArrangeTrees(Scene scene, string areaId)
        {
            Transform trees = null;
            foreach (var r in scene.GetRootGameObjects()) if (r.name == "Layout") trees = r.transform.Find("Cây");
            var onGrass = GrassClumpBuilder.GrassTest(scene, out float edge, out var avoid);
            if (trees == null || onGrass == null) return "thiếu nhóm Cây hoặc bãi cỏ";
            var extras = areaId == "BASE" ? ExtraBaseTrees : ExtraVillageTrees;
            float planRadius = LayoutPlan.For(areaId).radius;
            edge -= 0.4f;   // mép bãi cỏ mờ dần

            var groups = new List<List<Transform>>();
            foreach (Transform t in trees)
                if (t.name.Contains(" body")) groups[groups.Count - 1].Add(t); else groups.Add(new List<Transform> { t });
            int removed = 0, moved = 0;
            for (int i = groups.Count - 1; i >= 0; i--)
            {
                var at = Flat(groups[i][0].position);
                bool extra = false;
                foreach (var e in extras) extra |= (at - e).sqrMagnitude < 0.2f * 0.2f;
                if (!extra) continue;
                foreach (var t in groups[i]) Object.DestroyImmediate(t.gameObject);
                groups.RemoveAt(i); removed++;
            }
            foreach (var g in groups)
            {
                var tree = g[0];
                var at = Flat(tree.position);
                float over = Reach(tree, at.normalized) - edge;
                if (over <= 0.02f) continue;
                // Ưu tiên kéo thẳng vào tâm; vướng lối đi, vật tương tác hoặc cây khác thì lệch dần sang hai bên.
                Vector2 best = at.normalized * (at.magnitude - over);
                for (int k = 0; k <= 12; k++)
                {
                    float angle = (k + 1) / 2 * 3f * (k % 2 == 0 ? 1f : -1f);
                    Vector2 p = Quaternion.Euler(0f, 0f, angle) * (at.normalized * (at.magnitude - over));
                    bool ok = onGrass(new Vector3(p.x, 0f, p.y));
                    foreach (var a in avoid) ok &= (Flat(a) - p).sqrMagnitude > 2.2f * 2.2f;
                    foreach (var o in groups) ok &= o == g || (Flat(o[0].position) - p).sqrMagnitude > 2.6f * 2.6f;
                    if (ok) { best = p; break; }
                }
                var delta = new Vector3(best.x - at.x, 0f, best.y - at.y);
                tree.position += delta;
                CapsuleCollider trunk = null;
                foreach (var t in g)
                {
                    if (t == tree) continue;
                    if (t.TryGetComponent(out CapsuleCollider c)) { t.position += delta; trunk = c; }
                }
                foreach (var t in g)
                {
                    if (t == tree || trunk == null || !t.TryGetComponent(out BoxCollider box)) continue;
                    var c = Flat(trunk.transform.position);
                    var rim = c.normalized * (planRadius + 2.8f);
                    var size = new Vector3(trunk.radius * 2f, 1.8f, trunk.radius * 2f);
                    float y = t.position.y;
                    var span = new Bounds(new Vector3(c.x, y, c.y), size);
                    span.Encapsulate(new Bounds(new Vector3(rim.x, y, rim.y), size));
                    t.position = span.center; box.size = span.size;
                }
                moved++;
            }
            int bushes = DropOutsideBushes(trees.parent, edge);
            Physics.SyncTransforms();
            return $"bỏ {removed} cây, kéo {moved} cây vào trong, còn {groups.Count}; bỏ {bushes} bụi ngoài mép";
        }

        /// <summary>Bỏ bụi cây có tâm sát hoặc ngoài mép bãi cỏ, cùng hộp va chạm của nó (vách ranh giới vẫn giữ người chơi lại).</summary>
        static int DropOutsideBushes(Transform layout, float edge)
        {
            var doomed = new List<Transform>();
            foreach (var r in layout.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.name == "MAT_PF_Bush" && Flat(r.transform.position).magnitude > edge - 0.5f)
                    doomed.Add(r.transform);
            var bodies = layout.Find("Va chạm");
            foreach (var bush in doomed)
            {
                var at = Flat(bush.position);
                Transform match = null; float best = 6f;   // lệch hướng tối đa (độ)
                if (bodies != null)
                    foreach (Transform b in bodies)
                    {
                        if (b.name != "PF_Bush body" || !b.TryGetComponent(out BoxCollider box)) continue;
                        float off = Vector2.Angle(Flat(b.position), at);
                        var gap = Flat(b.position) - at;
                        if (off < best && Mathf.Abs(gap.x) <= box.size.x * 0.5f && Mathf.Abs(gap.y) <= box.size.z * 0.5f) { best = off; match = b; }
                    }
                if (match != null) Object.DestroyImmediate(match.gameObject);
                var top = bush;
                while (top.parent != null && top.parent.parent != layout) top = top.parent;
                Object.DestroyImmediate(top.gameObject);
            }
            return doomed.Count;
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>Tán cây vươn xa tâm bản đồ bao nhiêu theo hướng dir.</summary>
        static float Reach(Transform tree, Vector2 dir)
        {
            float far = 0f;
            foreach (var r in tree.GetComponentsInChildren<MeshRenderer>())
            {
                var b = r.bounds;
                far = Mathf.Max(far, Vector2.Dot(Flat(b.center), dir) + new Vector2(b.extents.x * dir.x, b.extents.z * dir.y).magnitude);
            }
            return far;
        }

        static void PostProcessing(Scene scene)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
                var color = profile.Add<ColorAdjustments>();
                color.saturation.Override(10f); color.contrast.Override(5f); color.postExposure.Override(0.06f);
                var bloom = profile.Add<Bloom>();
                bloom.threshold.Override(0.95f); bloom.intensity.Override(0.35f); bloom.scatter.Override(0.6f);
                foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
                EditorUtility.SetDirty(profile);
            }
            // Giữ nguyên màu gốc: không để profile mặc định của dự án nén màu làm trời ngả xám.
            if (!profile.TryGet<Tonemapping>(out var tone))
            {
                tone = profile.Add<Tonemapping>();
                AssetDatabase.AddObjectToAsset(tone, profile);
            }
            tone.mode.Override(TonemappingMode.None);
            EditorUtility.SetDirty(tone); EditorUtility.SetDirty(profile);
            GameObject go = null;
            foreach (var r in scene.GetRootGameObjects()) if (r.name == VolumeName) go = r;
            if (go == null) { go = new GameObject(VolumeName); SceneManager.MoveGameObjectToScene(go, scene); }
            var volume = go.GetComponent<Volume>();
            if (volume == null) volume = go.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 1f; volume.sharedProfile = profile;
            foreach (var r in scene.GetRootGameObjects())
                foreach (var cam in r.GetComponentsInChildren<Camera>(true))
                {
                    if (!cam.CompareTag("MainCamera")) continue;
                    var d = cam.GetUniversalAdditionalCameraData();
                    d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                    EditorUtility.SetDirty(d);
                }
        }

        // ---------- thư viện prefab ----------

        /// <summary>
        /// Mỗi mô hình thành một prefab kéo thả được: gốc đứng thẳng, tâm ở chân vật, có lưới gần/xa. Phần của cỗ máy giữ chung một gốc,
        /// nên đặt cùng vị trí là khớp nhau. Prefab chỉ có hình; không thay vật đang có trong scene.
        /// </summary>
        [MenuItem("SevenDays/Build/Tạo prefab module từ mô hình")]
        public static void ModulesMenu()
        {
            int made = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Mesh", new[] { Hybrid.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(g), id = Path.GetFileNameWithoutExtension(path);
                if (!id.EndsWith("_Near")) continue;
                id = id.Substring(0, id.Length - 5);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(Mats + id + ".mat");
                if (mat == null) continue;   // chưa có vật liệu trong bộ chính
                made += Module(Group(id), id, path, Hybrid + id + "_Far.asset", mat, null);
            }
            foreach (var stage in new[] { "Damaged", "Restored" })
                foreach (var part in new[] { "Frame", "M01_Gears", "M02_Core", "M05_Controls" })
                {
                    string id = stage + "_" + part;
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(Stages + (stage == "Damaged" ? "SM_Block_Machine" : "SM_Machine") + ".mat");
                    made += Module("Machine", "MOD_Machine_" + id, Stages + id + "_Near.asset", Stages + id + "_Far.asset", mat, AssetDatabase.LoadAssetAtPath<Mesh>(Stages + stage + "_Frame_Near.asset"));
                }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ArtUnify] {made} prefab module trong {ModuleFolder}.");
        }

        static string Group(string id) =>
            id.StartsWith("SM_ENV") ? "Nature" : id.StartsWith("SM_HOUSE") ? "Houses" : id.StartsWith("SM_MACHINE") ? "Machine" :
            id.StartsWith("SM_INT") ? "Interior" : id.Contains("Crystal") || id.Contains("Berry") ? "Nature" : "Landmarks";

        static int Module(string group, string id, string nearPath, string farPath, Material mat, Mesh frame)
        {
            var near = AssetDatabase.LoadAssetAtPath<Mesh>(nearPath);
            var far = AssetDatabase.LoadAssetAtPath<Mesh>(farPath);
            if (near == null || far == null || mat == null) { Debug.LogWarning("[ArtUnify] Bỏ qua " + id + ": thiếu lưới hoặc vật liệu."); return 0; }
            string folder = ModuleFolder + "/" + group;
            Directory.CreateDirectory(folder);
            AssetDatabase.ImportAsset(ModuleFolder); AssetDatabase.ImportAsset(folder);
            var root = new GameObject(id.StartsWith("SM_") ? "MOD_" + id.Substring(3) : id);
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            Lods(model, near, far, mat);
            if (frame != null) model.transform.localPosition = Vector3.down * frame.bounds.min.y;   // lưới cỗ máy đã đứng sẵn; mọi phần nâng cùng một mức
            else
            {
                model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var c = model.transform.TransformPoint(near.bounds.center);
                model.transform.localPosition = new Vector3(-c.x, near.bounds.size.z * 0.5f - c.y, -c.z);
            }
            PrefabUtility.SaveAsPrefabAsset(root, folder + "/" + root.name + ".prefab");
            Object.DestroyImmediate(root);
            return 1;
        }

        static void Lods(GameObject go, Mesh near, Mesh far, Material mat)
        {
            var lods = new LOD[2];
            for (int i = 0; i < 2; i++)
            {
                var part = new GameObject(i == 0 ? "Near" : "Far");
                part.transform.SetParent(go.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = i == 0 ? near : far;
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                lods[i] = new LOD(i == 0 ? 0.23f : 0.005f, new Renderer[] { mr });
            }
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(lods); group.RecalculateBounds();
        }
    }
}
