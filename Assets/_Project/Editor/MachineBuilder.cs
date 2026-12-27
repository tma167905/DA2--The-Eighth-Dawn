using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Presentation.Repair;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Cỗ máy liền khối ở căn cứ: một bệ gỗ bát giác, trên đó là sáu bộ phận (bánh răng, quả cầu năng lượng, dây truyền dẫn, nồi làm mát,
    /// bảng điều khiển, đồng hồ định vị). Người chơi sửa trực tiếp trên từng bộ phận thay vì sáu quầy M01–M06 riêng.
    /// Mã M01–M06 vẫn giữ trong dữ liệu; RepairBay của từng mô-đun được dời tới bộ phận tương ứng.
    /// Chạy lại được nhiều lần; giữ nguyên phần cảnh làm tay khác. Menu: SevenDays/Build/Cỗ máy liền khối (BASE).
    /// </summary>
    public static class MachineBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/Area_BASE.unity";
        const string GeneratedFolder = "Assets/_Project/Art/Generated";
        const string RootName = "Machine";

        /// <summary>Tâm bệ máy: giữa căn cứ, phía bắc lối đi ngang, trước vòng dịch chuyển.</summary>
        public static readonly Vector3 Center = new Vector3(0f, 0f, 4.2f);   // căn cứ thu nhỏ (BaseHub.Shrink)
        public const float Radius = 3.2f, Top = 0.2f;

        /// <summary>
        /// Cần khởi động: bên trái bảng điều khiển, đứng trên mặt đất ngay ngoài lan can (đặt sát mép bệ thì đế chìa ra ngoài, trông lơ lửng).
        /// Đế cao 0,5 m tính từ mặt đất (gốc cần ở y 0,6, đế lệch −0,35).
        /// </summary>
        public static Vector3 LeverPosition => Center + new Vector3(-3.75f, 0.6f, -1.15f);
        public const float LeverRadius = 0.6f;

        // Bộ phận: mô-đun, mô hình, vị trí trên bệ (x, z), chiều cao mong muốn (m).
        struct Part
        {
            public string module, model; public Vector2 at; public float height;
            public Part(string m, string model, float x, float z, float h) { module = m; this.model = model; at = new Vector2(x, z); height = h; }
        }

        static readonly Part[] Parts =
        {
            new Part("M06", "SM_MACHINE_06_Clock", -1.4f, 1.3f, 2.6f),
            new Part("M04", "SM_MACHINE_04_Boiler", 1.6f, 1.0f, 1.9f),
            new Part("M02", null, 0.1f, 0.2f, 0f),                      // quả cầu năng lượng dựng riêng
            new Part("M05", "SM_MACHINE_07_Lever", -2.0f, -1.0f, 1.0f),
            new Part("M03", "SM_MACHINE_03_Cables", -0.6f, -2.1f, 0.55f),
            new Part("M01", "SM_MACHINE_01_Gears", 1.7f, -1.3f, 1.4f),
        };

        [MenuItem("SevenDays/Build/Cỗ máy liền khối (BASE)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Build(scene);
            EditorSceneManager.SaveScene(scene);
            UpdateTexts();
            AssetDatabase.SaveAssets();
            Debug.Log("[MachineBuilder] Đã dựng cỗ máy liền khối ở căn cứ.");
        }

        /// <summary>Dựng (hoặc dựng lại) cỗ máy trong scene căn cứ đang mở.</summary>
        public static void Build(Scene scene)
        {
            var sites = Root(scene, "Sites");
            var anchors = Root(scene, "Anchors");
            if (sites == null || anchors == null) { Debug.LogError("[MachineBuilder] Scene thiếu Sites/Anchors."); return; }

            RemoveOldBooths(scene);
            // Gỡ khoang khỏi bản dựng cũ trước khi xoá, để giữ RepairBay và các tham chiếu của nó.
            var old = sites.Find(RootName);
            if (old != null)
            {
                foreach (var bay in old.GetComponentsInChildren<Transform>(true))
                    if (bay.name.StartsWith("Bay_M")) bay.SetParent(sites, true);
                Object.DestroyImmediate(old.gameObject);
            }

            var root = GreyboxKit.Child(RootName, sites, Center).transform;
            root.gameObject.isStatic = true;
            Platform(root);

            foreach (var p in Parts)
            {
                var part = GreyboxKit.Child("Part_" + p.module + "_" + Clean(MachineParts.Name(p.module)), root, new Vector3(p.at.x, Top, p.at.y)).transform;
                if (p.module == "M02") EnergyOrb(part); else Model(part, p);
                var bounds = BoundsOf(part);
                var col = part.gameObject.AddComponent<BoxCollider>();
                col.center = part.InverseTransformPoint(bounds.center);
                col.size = bounds.size;
                part.gameObject.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
                Hook(sites, anchors, root, part, p.module, bounds);
            }

            ClockworkBuilder.Attach(root);
            var lever = Root(scene, "Story")?.Find("LaunchLever");
            if (lever != null)
            {
                lever.position = LeverPosition;
                var sc = lever.GetComponent<SphereCollider>(); if (sc != null) sc.radius = LeverRadius;
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // ---------- bệ ----------

        static void Platform(Transform root)
        {
            var body = MeshObject("Platform", root, OctagonMesh("Machine_Platform", Radius, Top), "MAT_Bronze");
            body.AddComponent<MeshCollider>().sharedMesh = body.GetComponent<MeshFilter>().sharedMesh;
            body.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
            var deck = MeshObject("Deck", root, OctagonMesh("Machine_Deck", Radius - 0.12f, 0.02f), "MAT_Terracotta");
            deck.transform.localPosition = new Vector3(0f, Top, 0f);

            // Bậc lên ở cạnh trước.
            float front = -Radius * Mathf.Cos(22.5f * Mathf.Deg2Rad);
            GreyboxKit.Box("Step", root, new Vector3(0f, 0.05f, front - 0.22f), new Vector3(2.2f, 0.1f, 0.45f), "MAT_Bronze");

            // Lan can quanh bệ, chừa cạnh trước.
            var rail = GreyboxKit.Child("Railing", root).transform;
            for (int i = 0; i < 8; i++)
            {
                Vector3 a = Corner(i), b = Corner(i + 1);
                GreyboxKit.Primitive(PrimitiveType.Cube, "Post", rail, a + Vector3.up * (Top + 0.28f), new Vector3(0.1f, 0.56f, 0.1f), "MAT_Terracotta", GameLayers.WorldGeometry);
                bool frontEdge = (a.z + b.z) * 0.5f < front + 0.01f;
                if (frontEdge) continue;
                Vector3 mid = (a + b) * 0.5f, d = b - a;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                GreyboxKit.Primitive(PrimitiveType.Cube, "Rail", rail, mid + Vector3.up * (Top + 0.5f), new Vector3(0.07f, 0.07f, d.magnitude), "MAT_Bronze", GameLayers.WorldGeometry, new Vector3(0f, yaw, 0f));
                GreyboxKit.Primitive(PrimitiveType.Cube, "RailLow", rail, mid + Vector3.up * (Top + 0.22f), new Vector3(0.05f, 0.05f, d.magnitude), "MAT_Bronze", GameLayers.WorldGeometry, new Vector3(0f, yaw, 0f));
            }
        }

        /// <summary>Góc bát giác, cạnh phẳng hướng về ±x, ±z.</summary>
        static Vector3 Corner(int i)
        {
            float a = (22.5f + 45f * i) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * Radius, 0f, Mathf.Sin(a) * Radius);
        }

        // ---------- bộ phận ----------

        static void Model(Transform part, Part p)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/" + p.model + ".fbx");
            if (prefab == null) { Debug.LogWarning("[MachineBuilder] Thiếu mô hình " + p.model); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, part);
            go.transform.localRotation = Quaternion.Euler(270f, 180f, 0f);   // như bản đặt tay: mặt trước quay về phía nam
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/DawnLandscape/" + p.model + ".mat");
            if (mat != null) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            go.transform.localScale = Vector3.one;
            var b = BoundsOf(go.transform);
            float scale = b.size.y > 0.001f ? p.height / b.size.y : 1f;
            go.transform.localScale = Vector3.one * scale;
            // Đặt đáy mô hình lên mặt bệ, tâm ngang đúng vị trí đã định.
            b = BoundsOf(go.transform);
            go.transform.position += new Vector3(part.position.x - b.center.x, part.position.y - b.min.y, part.position.z - b.center.z);
        }

        /// <summary>Quả cầu kính trên chân đế đồng, hai vòng định hướng và tinh thể phát sáng bên trong (lõi năng lượng, M02).</summary>
        static void EnergyOrb(Transform part)
        {
            GreyboxKit.Primitive(PrimitiveType.Cylinder, "Pedestal", part, new Vector3(0f, 0.12f, 0f), new Vector3(0.95f, 0.12f, 0.95f), "MAT_Bronze", null, null, false);
            GreyboxKit.Primitive(PrimitiveType.Cylinder, "Neck", part, new Vector3(0f, 0.36f, 0f), new Vector3(0.5f, 0.12f, 0.5f), "MAT_WarmGold", null, null, false);
            const float cy = 1.08f, d = 1.15f;
            var glass = GreyboxKit.Primitive(PrimitiveType.Sphere, "Glass", part, new Vector3(0f, cy, 0f), Vector3.one * d, "MAT_LightBlue", null, null, false);
            glass.GetComponent<MeshRenderer>().sharedMaterial = GlassMaterial();
            var ring = TorusMesh("Machine_OrbRing", d * 0.56f, 0.035f);
            MeshObject("RingA", part, ring, "MAT_WarmGold").transform.SetLocalPositionAndRotation(new Vector3(0f, cy, 0f), Quaternion.Euler(90f, 0f, 20f));
            MeshObject("RingB", part, ring, "MAT_WarmGold").transform.SetLocalPositionAndRotation(new Vector3(0f, cy, 0f), Quaternion.Euler(20f, 60f, 0f));
            MeshObject("RingBase", part, ring, "MAT_WarmGold").transform.SetLocalPositionAndRotation(new Vector3(0f, cy - d * 0.42f, 0f), Quaternion.identity);

            var crystal = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/SM_A01_08_Crystal_Single.fbx");
            if (crystal != null)
            {
                var c = (GameObject)PrefabUtility.InstantiatePrefab(crystal, part);
                c.name = "Core";
                c.transform.localRotation = Quaternion.Euler(270f, 0f, 0f);
                c.transform.localScale = Vector3.one;
                var b = BoundsOf(c.transform);
                float s = b.size.y > 0.001f ? 0.5f / b.size.y : 1f;
                c.transform.localScale = Vector3.one * s;
                b = BoundsOf(c.transform);
                c.transform.position += part.position + new Vector3(0f, cy, 0f) - b.center;
            }
            var light = GreyboxKit.Child("CoreLight", part, new Vector3(0f, cy, 0f)).AddComponent<Light>();
            light.type = LightType.Point; light.range = 3.5f; light.intensity = 2.2f; light.color = new Color(0.62f, 0.79f, 0.87f); light.shadows = LightShadows.None;
        }

        /// <summary>Dời khoang sửa (RepairBay, camera, mặt phẳng thao tác) của mô-đun tới trước bộ phận.</summary>
        static void Hook(Transform sites, Transform anchors, Transform root, Transform part, string module, Bounds b)
        {
            var bay = sites.Find("Bay_" + module);
            var cam = anchors.Find("CameraAnchor_" + module);
            var snap = anchors.Find("SnapPoint_" + module);
            if (bay == null || cam == null || snap == null) { Debug.LogWarning("[MachineBuilder] Thiếu khoang " + module); return; }

            // Hộp xám cũ của quầy: bỏ hình và va chạm, chỉ giữ làm gốc chứa vùng tương tác.
            foreach (var c in bay.GetComponents<Component>())
                if (c is MeshRenderer || c is MeshFilter || c is Collider) Object.DestroyImmediate(c);
            var label = bay.Find("Label"); if (label != null) Object.DestroyImmediate(label.gameObject);
            bay.SetParent(part, false);
            bay.localPosition = Vector3.zero; bay.localRotation = Quaternion.identity; bay.localScale = Vector3.one;

            float front = b.min.z;
            snap.position = new Vector3(b.center.x, Top + 1.3f, front - 0.25f);
            cam.SetPositionAndRotation(snap.position + new Vector3(0f, 0.4f, -2.9f), Quaternion.Euler(12f, 0f, 0f));

            var trig = bay.GetComponentInChildren<RepairBay>(true);
            if (trig == null) return;
            trig.transform.position = new Vector3(b.center.x, Top + 1.0f, front - 0.45f);
            trig.transform.rotation = Quaternion.identity;
            var box = trig.GetComponent<BoxCollider>();
            if (box != null) box.size = new Vector3(Mathf.Max(1.1f, Mathf.Min(b.size.x, 1.6f)), 2f, 0.9f);
            GreyboxKit.SetRef(trig, "machineRoot", root);
        }

        // ---------- dọn quầy cũ ----------

        static void RemoveOldBooths(Scene scene)
        {
            var art = Root(scene, "Dawn Landscape");
            if (art == null) return;
            var doomed = new List<GameObject>();
            foreach (Transform t in art)
                if ((t.name.StartsWith("SM_BASE_05_Repair") || t.name.StartsWith("SM_MACHINE_")) && Mathf.Abs(t.position.z - 8f) < 1.5f && Mathf.Abs(t.position.x) < 12f)
                    doomed.Add(t.gameObject);
            foreach (var go in doomed) Object.DestroyImmediate(go);
            if (doomed.Count > 0) Debug.Log($"[MachineBuilder] Đã gỡ {doomed.Count} vật của sáu quầy cũ.");
        }

        // ---------- chữ hiện cho người chơi trong dữ liệu đã dựng ----------

        static readonly (string path, string from, string to)[] Texts =
        {
            ("Assets/_Project/Data/Areas/Area_BASE.asset", "Tháo lõi cũ ở khoang M02 trước.", "Tháo lõi cũ trong quả cầu năng lượng trước."),
            ("Assets/_Project/Data/Books/Book_BOOK02.asset", "Chọn con nào cho khoang M05?", "Chọn con nào cho bảng điều khiển?"),
            ("Assets/_Project/Data/Items/Item_CRA05.asset", "Mài từ đá năng lượng ở khoang M02.", "Mài từ đá năng lượng, lắp vào quả cầu năng lượng."),
            ("Assets/_Project/Data/Dialogue/Dialogue_NPC04_Nolan.asset", "Chỉ còn M01, M02 với M05 thôi.", "Chỉ còn cụm bánh răng, lõi năng lượng với bảng điều khiển thôi."),
        };

        public static void UpdateTexts()
        {
            foreach (var (path, from, to) in Texts)
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                var it = so.GetIterator();
                bool changed = false;
                while (it.Next(true))
                    if (it.propertyType == SerializedPropertyType.String && it.stringValue.Contains(from)) { it.stringValue = it.stringValue.Replace(from, to); changed = true; }
                if (changed) { so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(asset); }
            }
        }

        // ---------- tiện ích ----------

        static Transform Root(Scene scene, string name)
        {
            foreach (var r in scene.GetRootGameObjects()) if (r.name == name) return r.transform;
            return null;
        }

        static string Clean(string s) => s.Replace(' ', '_');

        static Bounds BoundsOf(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, string material)
        {
            var go = GreyboxKit.Child(name, parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GreyboxMaterials.Get(material);
            return go;
        }

        static Mesh SaveMesh(string name, Mesh built)
        {
            GreyboxKit.EnsureFolder(GeneratedFolder);
            string path = GeneratedFolder + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = built; AssetDatabase.CreateAsset(mesh, path); return mesh; }
            mesh.Clear();
            mesh.vertices = built.vertices; mesh.normals = built.normals; mesh.uv = built.uv; mesh.triangles = built.triangles;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            Object.DestroyImmediate(built);
            return mesh;
        }

        /// <summary>Lăng trụ bát giác đặc, đáy ở y = 0, mặt phẳng (flat shading).</summary>
        static Mesh OctagonMesh(string name, float radius, float height)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3 P(int i, float y) { float a = (22.5f + 45f * i) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius); }
            // mặt trên
            int c = v.Count; v.Add(new Vector3(0f, height, 0f)); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < 8; i++) { var p = P(i, height); v.Add(p); n.Add(Vector3.up); uv.Add(new Vector2(p.x / radius * 0.5f + 0.5f, p.z / radius * 0.5f + 0.5f)); }
            for (int i = 0; i < 8; i++) { tri.Add(c); tri.Add(c + 1 + (i + 1) % 8); tri.Add(c + 1 + i); }
            // mặt bên
            for (int i = 0; i < 8; i++)
            {
                Vector3 a0 = P(i, 0f), b0 = P(i + 1, 0f), a1 = P(i, height), b1 = P(i + 1, height);
                var normal = Vector3.Cross(b0 - a0, a1 - a0).normalized;
                if (Vector3.Dot(normal, (a0 + b0) * 0.5f) < 0f) normal = -normal;
                int s = v.Count;
                v.Add(a0); v.Add(b0); v.Add(b1); v.Add(a1);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                tri.Add(s); tri.Add(s + 2); tri.Add(s + 1); tri.Add(s); tri.Add(s + 3); tri.Add(s + 2);
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            // Đảm bảo mặt hướng ra ngoài: tam giác ngược chiều pháp tuyến thì đảo.
            FixWinding(m);
            m.RecalculateBounds();
            return SaveMesh(name, m);
        }

        /// <summary>Vòng xuyến nằm trong mặt phẳng XZ.</summary>
        static Mesh TorusMesh(string name, float ring, float tube, int seg = 48, int sides = 10)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                for (int j = 0; j <= sides; j++)
                {
                    float w = j / (float)sides * Mathf.PI * 2f;
                    var normal = dir * Mathf.Cos(w) + Vector3.up * Mathf.Sin(w);
                    v.Add(dir * ring + normal * tube); n.Add(normal); uv.Add(new Vector2(i / (float)seg, j / (float)sides));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j, b = a + sides + 1;
                    tri.Add(a); tri.Add(a + 1); tri.Add(b); tri.Add(b); tri.Add(a + 1); tri.Add(b + 1);
                }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            FixWinding(m);
            m.RecalculateBounds();
            return SaveMesh(name, m);
        }

        /// <summary>Đảo những tam giác có chiều quấn ngược với pháp tuyến đỉnh (Unity coi chiều kim đồng hồ là mặt trước).</summary>
        static void FixWinding(Mesh m)
        {
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
            }
            m.triangles = t;
        }

        /// <summary>Kính trong suốt màu lam nhạt cho quả cầu (URP Lit, Transparent).</summary>
        static Material GlassMaterial()
        {
            const string path = "Assets/_Project/Materials/MAT_MachineGlass.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            var color = new Color(0.62f, 0.79f, 0.87f, 0.28f);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_Smoothness", 0.9f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
