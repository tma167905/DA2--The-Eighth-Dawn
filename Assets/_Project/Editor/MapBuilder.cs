using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Dựng hai map của bản GDD v3.4: BASE (bán kính 25 m) và A01 (38 m), cùng dữ liệu, Persistent và Build Settings.
    /// Map là khối trống có nhãn để chơi thử và canh tỉ lệ; nhân vật dùng model thật, đồ trang trí và cây cỏ do <see cref="MapDecorator"/> đặt. Muốn thay một khối bằng model: lưu prefab
    /// cùng tên vào <c>Assets/_Project/Prefabs/Map</c> (ví dụ ThuVien.prefab, gốc ở giữa đáy) rồi chạy lại menu.
    /// Khối giữ nguyên collider và vùng tương tác, nên đổi hình không ảnh hưởng gameplay.
    /// Menu: SevenDays/Build/Maps (BASE, A01).
    /// </summary>
    public static class MapBuilder
    {
        const string AreaDataFolder = "Assets/_Project/Data/Areas";
        const string SceneFolder = "Assets/_Project/Scenes";

        sealed class Ctx
        {
            public Transform Env, Sites, Anchors, Boundary;
            public float R;   // bán kính map tròn
        }

        const string ModelFolder = "Assets/_Project/Prefabs/Map", CharacterFolder = "Assets/_Project/Prefabs/Characters";

        sealed class MapSpec
        {
            public readonly string Id, Display;
            public readonly bool Hub;
            public readonly System.Action<Ctx> Build;
            public readonly float Radius;
            public MapSpec(string id, string display, bool hub, System.Action<Ctx> build, float radius) { Id = id; Display = display; Hub = hub; Build = build; Radius = radius; }
        }

        static readonly MapSpec[] Maps =
        {
            new MapSpec("BASE", "Căn cứ", true, BuildBase, 25f),
            new MapSpec("A01", "Khu định cư", false, BuildA01, 38f),
        };

        /// <summary>Dựng lại toàn bộ theo GDD v3.4: vật phẩm, hai map, 12 việc sửa, cốt truyện.</summary>
        [MenuItem("SevenDays/Build/Maps (BASE, A01)")]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PropFoundryImporter.Import();
            ItemDataBuilder.Build();
            BuildScenes(Maps);
            WirePersistent();
            StoryDataBuilder.Build();   // dựng lại scene thì phải gắn lại nhật ký, Nolan, cần khởi động
            EditorSceneManager.OpenScene(PersistentSceneBuilder.PersistentPath, OpenSceneMode.Single);
            Debug.Log("[SevenDays] Xong: 2 map, 12 việc sửa, 3 ngày. Bấm Play để chơi.");
        }

        /// <summary>
        /// Cập nhật hai map đã có theo GDD v3.4 §3.3 mà KHÔNG dựng lại: giữ nguyên trang trí, Dawn Landscape và mọi chỉnh tay.
        /// Chỉ thay điểm nhặt ở bãi phế liệu và bãi đá, thêm cửa kho, khóa BOOK02 trong kho, rồi cập nhật dữ liệu và gốc "Story".
        /// Chạy lại nhiều lần được.
        /// </summary>
        [MenuItem("SevenDays/Build/Update A01 in place (GDD 3.4, keep art)")]
        public static void PatchInPlace()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var s in Maps) EnsureArea(s.Id, s.Display, "Area_" + s.Id, s.Hub);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene($"{SceneFolder}/Area_A01.unity", OpenSceneMode.Single);
            var c = new Ctx { R = 38f };
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Sites") c.Sites = root.transform;
                else if (root.name == "Anchors") c.Anchors = root.transform;
                else if (root.name == "Environment") c.Env = root.transform;
            }
            if (c.Sites == null || c.Anchors == null) { Debug.LogError("[MapBuilder] Area_A01 thiếu Sites/Anchors. Dùng menu Maps để dựng mới."); return; }

            // Gỡ điểm nhặt cũ (hai nhóm hợp kim, một nhóm đá) và những gì lần vá trước đã thêm.
            string[] stale = { "A01_MAT01_", "A01_MAT04_", "A01_SCRAP_" };
            var remove = new List<GameObject>();
            foreach (Transform t in c.Sites) if (System.Array.Exists(stale, p => t.name.StartsWith("CandMarker_" + p)) || t.name == "KhoSauXuong_Door") remove.Add(t.gameObject);
            foreach (Transform t in c.Anchors) if (System.Array.Exists(stale, p => t.name.StartsWith("PickupCandidate_" + p))) remove.Add(t.gameObject);
            foreach (var go in remove) Object.DestroyImmediate(go);

            var scrap = new[] { new Vector2(13.5f, -26f), new Vector2(15.5f, -22f), new Vector2(21f, -27.5f), new Vector2(20.5f, -22f), new Vector2(22.5f, -24.5f) };
            for (int i = 0; i < scrap.Length; i++) Candidates(c, ScrapYard.Group(i), scrap[i]);
            foreach (var (name, x, z) in StoneSamples) Candidates(c, "A01_MAT04_" + name, new Vector2(x, z));
            ShedDoor(c, new Vector3(26.6f, 1f, -0.7f));
            var shelf = c.Sites.Find("Shelf_BOOK02");
            if (shelf != null && shelf.TryGetComponent<BookInteractable>(out var book))
            {
                var so = new SerializedObject(book);
                so.FindProperty("requiredFlag").FindPropertyRelative("value").stringValue = VillageFlags.ShedOpened.Value;
                so.FindProperty("lockedReason").stringValue = "Cần mở cửa kho trước.";
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning("[MapBuilder] Không thấy Shelf_BOOK02 ở A01; BOOK02 sẽ không bị khóa trong kho.");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[MapBuilder] A01: gỡ {remove.Count} điểm cũ, thêm 5 điểm phế liệu, 4 mẫu đá và cửa kho.");

            WirePersistent();
            StoryDataBuilder.Build();
            EditorSceneManager.OpenScene(PersistentSceneBuilder.PersistentPath, OpenSceneMode.Single);
            Debug.Log("[SevenDays] Đã cập nhật theo GDD 3.4, giữ nguyên trang trí. Bấm Play để chơi.");
        }

        static void BuildScenes(MapSpec[] specs)
        {
            GreyboxMaterials.EnsureAll();
            GreyboxKit.EnsureFolder(SceneFolder);
            GreyboxKit.EnsureFolder(AreaDataFolder);
            GreyboxKit.EnsureFolder(ModelFolder);
            foreach (var s in specs) EnsureArea(s.Id, s.Display, "Area_" + s.Id, s.Hub);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            foreach (var s in specs)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var ctx = NewCtx(s.Radius);
                Floor(ctx, "MAT_GreenGray");
                Boundary(ctx);
                s.Build(ctx);
                PlaceModels(ctx.Sites);
                MapDecorator.Decorate(s.Id, s.Radius, ctx.Sites, ctx.Anchors, ctx.Boundary, ctx.Env);
                AreaPreviewCameraBuilder.Add(scene, s.Radius);
                if (s.Id == "BASE") MachineBuilder.Build(scene);   // sáu khoang gắn vào cỗ máy liền khối
                GrassClumpBuilder.Build(scene, s.Id, s.Id == "BASE" ? 41 : 73);   // cỏ theo cụm
                EditorSceneManager.SaveScene(scene, $"{SceneFolder}/Area_{s.Id}.unity");
            }
        }

        /// <summary>Thay hình của từng khối bằng prefab cùng tên trong ModelFolder, nếu có. Collider và component của khối giữ nguyên.</summary>
        static void PlaceModels(Transform sites)
        {
            var blocks = new List<Transform>();
            foreach (Transform t in sites) blocks.Add(t);
            foreach (var block in blocks)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/{block.name}.prefab");
                if (prefab == null) continue;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, sites);
                model.name = "Model_" + block.name;
                model.transform.SetPositionAndRotation(new Vector3(block.position.x, 0f, block.position.z), block.rotation);
                foreach (var col in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                foreach (var r in block.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
        }

        // ---------- hạ tầng ----------
        static Ctx NewCtx(float radius)
        {
            var c = new Ctx { R = radius };
            c.Env = new GameObject("Environment").transform;
            c.Sites = new GameObject("Sites").transform;
            c.Anchors = new GameObject("Anchors").transform;
            c.Boundary = new GameObject("Boundary").transform;
            c.Anchors.gameObject.layer = LayerMask.NameToLayer(GameLayers.Anchor);
            return c;
        }

        // Sàn tròn: cylinder + MeshCollider (cylinder mặc định dùng CapsuleCollider không khớp đĩa phẳng).
        static void Floor(Ctx c, string mat)
        {
            var go = GreyboxKit.Primitive(PrimitiveType.Cylinder, "Floor", c.Env, new Vector3(0, -0.5f, 0), new Vector3(c.R * 2f, 0.5f, c.R * 2f), mat, GameLayers.WorldGeometry, null, false);
            go.AddComponent<MeshCollider>();
        }

        // Vách đá bao quanh theo vòng tròn (GDD §3.1: ranh giới che bằng vách đá, không có đường đi bộ nối khu).
        static void Boundary(Ctx c)
        {
            const int segments = 40;
            float thick = 3f, h = 5f;
            float rr = c.R + thick / 2f - 0.5f;                       // mép trong ≈ R - 0.5 (chồng nhẹ để kín)
            float width = 2f * Mathf.PI * rr / segments + 1.2f;        // chồng mép để không hở
            for (int i = 0; i < segments; i++)
            {
                float ang = i * 360f / segments;
                var dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
                var go = GreyboxKit.Box($"Cliff_{i:00}", c.Boundary, dir * rr + Vector3.up * (h / 2f), new Vector3(width, h, thick), "MAT_BlackBrown", GameLayers.WorldGeometry, new Vector3(0, ang, 0));
            }
        }

        // Cổng (placeholder, logic thật ở S5.4) + điểm xuất hiện mặc định.
        static void Gate(Ctx c)
        {
            float z = -c.R + 5f;
            var disc = GreyboxKit.Primitive(PrimitiveType.Cylinder, "Gate_Portal_Placeholder", c.Sites, new Vector3(0, 0.05f, z), new Vector3(5, 0.05f, 5), "MAT_Lilac", GameLayers.Portal, null, false);
            Label(disc.transform, "CỔNG", 1.2f);
            // Vùng tương tác của cổng (S5.4) và chỗ nghỉ cạnh cổng (S5.3: nghỉ chỉ ở căn cứ/cổng — GDD §2.3).
            var gp = new GameObject("Portal_Interact");
            gp.transform.SetParent(c.Sites, false);
            gp.transform.position = new Vector3(0, 1f, z);
            gp.layer = LayerMask.NameToLayer(GameLayers.Interactable);
            var gc = gp.AddComponent<BoxCollider>(); gc.isTrigger = true; gc.size = new Vector3(6f, 2f, 6f);
            gp.AddComponent<PortalInteractable>();
            // Bỏ bệ nghỉ cạnh cổng theo góp ý người chơi (bệ khối vuông gây rối, chữ "Nghỉ" bị ngược).
            var sp = new GameObject("Spawn_Default").AddComponent<SpawnPoint>();
            sp.transform.SetParent(c.Anchors, false);
            sp.transform.position = new Vector3(0, 0.1f, z + 3.5f);
            sp.gameObject.layer = LayerMask.NameToLayer(GameLayers.Anchor);
        }

        // Chỗ nghỉ: khối nhỏ + vùng tương tác (layer Interactable) mang RestInteractable.
        // Khoang sửa chữa (S6.6): vùng chạm trigger phía trước + RepairBay (camera = CameraAnchor, mặt phẳng thao tác = SnapPoint).
        static void RepairBayFor(GameObject bay, string id, float x, Transform cam, Transform snap)
        {
            var trig = new GameObject("Interact_" + id);
            trig.transform.SetParent(bay.transform, false);
            trig.transform.position = new Vector3(x, 1.0f, 4.6f);
            trig.layer = LayerMask.NameToLayer(GameLayers.Interactable);
            var col = trig.AddComponent<BoxCollider>(); col.isTrigger = true; col.size = new Vector3(1.1f, 2f, 0.9f);
            var rb = trig.AddComponent<SevenDays.Presentation.Repair.RepairBay>();
            var so = new SerializedObject(rb);
            so.FindProperty("moduleId").stringValue = id;
            so.FindProperty("cameraAnchor").objectReferenceValue = cam;
            so.FindProperty("workAnchor").objectReferenceValue = snap;
            so.FindProperty("matPart").objectReferenceValue = GreyboxMaterials.Get("MAT_Terracotta");
            so.FindProperty("matLatch").objectReferenceValue = GreyboxMaterials.Get("MAT_WarmGold");
            so.FindProperty("matTarget").objectReferenceValue = GreyboxMaterials.Get("MAT_LightBlue");
            so.FindProperty("matDone").objectReferenceValue = GreyboxMaterials.Get("MAT_Mint");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void RestSpot(Ctx c, string name, float x, float z)
        {
            var seat = GreyboxKit.Box(name, c.Sites, new Vector3(x, 0.3f, z), new Vector3(2f, 0.6f, 1.2f), "MAT_Mint");
            seat.layer = LayerMask.NameToLayer(GameLayers.Interactable);
            var col = seat.GetComponent<BoxCollider>(); col.isTrigger = true; col.size = new Vector3(2.4f, 3f, 2.4f);
            seat.AddComponent<RestInteractable>();
            Label(seat.transform, "Nghỉ", 1.0f, 1f);
        }

        static BookInteractable BookShelf(Ctx c, string name, float x, float z, float width, string label, SevenDays.Data.BookDefinition book)
        {
            var shelf = GreyboxKit.Box(name, c.Sites, new Vector3(x, 1f, z), new Vector3(width, 2f, 0.6f), "MAT_Lilac");
            shelf.layer = LayerMask.NameToLayer(GameLayers.Interactable);
            var col = shelf.GetComponent<BoxCollider>(); col.isTrigger = true; col.size = new Vector3(1f + 1.2f / width, 2f, 4f);
            var bi = shelf.AddComponent<BookInteractable>();
            var so = new SerializedObject(bi);
            so.FindProperty("book").objectReferenceValue = book;
            so.ApplyModifiedPropertiesWithoutUndo();
            Label(shelf.transform, label, 1.6f, 1f);
            return bi;
        }

        /// <summary>Cửa kho sau xưởng: mở khi xong Q02 (Felix đưa chìa) và đã đọc BOOK01 (GDD v3.4 §3.3). Không chắn lối, chỉ khóa đồ bên trong.</summary>
        static void ShedDoor(Ctx c, Vector3 position)
        {
            var go = GreyboxKit.Primitive(PrimitiveType.Cube, "KhoSauXuong_Door", c.Sites, position, new Vector3(1.2f, 2f, 0.15f), "MAT_Interact", GameLayers.Interactable, null, false);
            var col = go.AddComponent<BoxCollider>(); col.isTrigger = true; col.size = new Vector3(1.4f, 1f, 8f);
            var door = go.AddComponent<DoorInteractable>();
            var so = new SerializedObject(door);
            so.FindProperty("prompt").stringValue = "E — Mở cửa kho";
            so.FindProperty("lockedReason").stringValue = "Cần chìa khóa của Felix. Hãy đọc sổ tay cơ khí rồi qua trao đổi với Felix.";
            so.FindProperty("openedFlag").FindPropertyRelative("value").stringValue = VillageFlags.ShedOpened.Value;
            var req = so.FindProperty("requiredFlags");
            req.arraySize = 2;
            req.GetArrayElementAtIndex(0).FindPropertyRelative("value").stringValue = VillageFlags.Q02Done.Value;
            req.GetArrayElementAtIndex(1).FindPropertyRelative("value").stringValue = VillageFlags.Book01.Value;
            so.ApplyModifiedPropertiesWithoutUndo();
            Label(go.transform, "Kho", 1.4f, 1f);
        }

        static readonly (string name, float x, float z)[] StoneSamples = { ("D", 0f, 25.2f), ("A", -5f, 27f), ("B", 5f, 28.5f), ("E", -1.5f, 29.5f) };

        // BOOK01 (GDD §5): đúng = nối theo ĐẶC TÍNH CHỊU LỰC, không theo màu/tên. Lời lẽ lựa chọn là placeholder (D-017).
        static SevenDays.Data.BookDefinition EnsureBook01() => EnsureBook("BOOK01", "Sổ tay vật liệu và cơ khí",
            "Thợ thuộc làng ghi: \"Đừng tin màu sáng hay cái tên của tấm kim loại. Hãy thử xem nó chịu được bao nhiêu lực rồi mới dùng.\"",
            "Làm sao nối nguyên lý này với dữ liệu gốc trong đồng hồ để chọn đúng tấm vật liệu cho máy?",
            new[] { "Chọn tấm có cùng màu với chi tiết cũ.", "Chọn tấm có cùng đặc tính chịu lực với chi tiết cũ.", "Chọn tấm có cùng tên gọi trong sổ." }, 1,
            new[] { "Màu chỉ là lớp ngoài; hai tấm cùng màu vẫn có thể chịu lực rất khác nhau.", "", "Tên gọi ở làng có thể trùng nhau giữa những vật liệu khác hẳn nhau." });

        // BOOK02 (GDD v3.4 §5.5): chọn chip theo giao thức và tình trạng, không theo hình dáng.
        static SevenDays.Data.BookDefinition EnsureBook02() => EnsureBook("BOOK02", "Sổ tay bảng điều khiển",
            "Trang đầu ghi: \"Ba con chip cùng hình, cùng màu. Bảng chỉ nghe con nói đúng thứ tiếng của nó, và còn nguyên vẹn.\"",
            "Trong kho có ba con chip giống hệt nhau. Chọn con nào cho bảng điều khiển?",
            new[] { "Con sáng bóng nhất.", "Con đúng giao thức của khay và không bị cháy.", "Con nào vừa khay thì lắp con đó." }, 1,
            new[] { "Vỏ sáng không cho biết bên trong còn chạy hay không.", "", "Cả ba con đều vừa khay. Vừa chưa chắc đã nói chuyện được với nhau." });

        static SevenDays.Data.BookDefinition EnsureBook(string id, string title, string body, string question, string[] options, int correct, string[] wrong)
        {
            string path = $"Assets/_Project/Data/Books/Book_{id}.asset";
            System.IO.Directory.CreateDirectory("Assets/_Project/Data/Books");
            var b = AssetDatabase.LoadAssetAtPath<SevenDays.Data.BookDefinition>(path);
            if (b == null) { b = ScriptableObject.CreateInstance<SevenDays.Data.BookDefinition>(); AssetDatabase.CreateAsset(b, path); }
            var so = new SerializedObject(b);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("title").stringValue = title;
            so.FindProperty("body").stringValue = body;
            so.FindProperty("question").stringValue = question;
            SetStrings(so.FindProperty("options"), options);
            so.FindProperty("correctIndex").intValue = correct;
            SetStrings(so.FindProperty("wrongFeedback"), wrong);
            so.FindProperty("document").objectReferenceValue = GuideBookBuilder.Ensure(id);   // các trang sách
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(b);
            AssetDatabase.SaveAssets();
            return b;
        }

        static void SetStrings(SerializedProperty arr, params string[] v)
        {
            arr.arraySize = v.Length;
            for (int i = 0; i < v.Length; i++) arr.GetArrayElementAtIndex(i).stringValue = v[i];
        }

        static GameObject Site(Ctx c, string name, float x, float z, float w, float d, float h, string mat, string label = null)
        {
            float ph = Mathf.Max(h, 0.2f);
            var go = GreyboxKit.Box(name, c.Sites, new Vector3(x, ph / 2, z), new Vector3(w, ph, d), mat);
            Label(go.transform, label ?? name, ph / 2 + 1.2f, 1f / Mathf.Max(w, 1f));
            // Waypoint trước mặt địa điểm (cạnh phía cổng) để S4.0 đo.
            Anchor(c, AnchorKind.Waypoint, name, x, z - d / 2 - 1.5f);
            return go;
        }

        static WorldAnchor Anchor(Ctx c, AnchorKind kind, string id, float x, float z, float y = 0.1f, string group = "", Vector3? euler = null)
        {
            var go = new GameObject();
            go.transform.SetParent(c.Anchors, false);
            go.transform.position = new Vector3(x, y, z);
            go.transform.rotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.layer = LayerMask.NameToLayer(GameLayers.Anchor);
            var a = go.AddComponent<WorldAnchor>();
            var so = new SerializedObject(a);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("id").stringValue = id;
            so.FindProperty("group").stringValue = group;
            so.ApplyModifiedPropertiesWithoutUndo();
            go.name = a.ExpectedName;
            return a;
        }

        static void Npc(Ctx c, string npcId, string name, float dx, float dz, float nx, float nz)
        {
            Anchor(c, AnchorKind.NpcDayPoint, npcId, dx, dz);
            Anchor(c, AnchorKind.NpcNightPoint, npcId, nx, nz);
            var v = GreyboxKit.Primitive(PrimitiveType.Capsule, $"{npcId}_{name}_Placeholder", c.Sites, new Vector3(dx, 0.5f, dz), new Vector3(0.5f, 0.5f, 0.5f), "MAT_Terracotta", GameLayers.Npc, collider: false);
            Label(v.transform, name, 0.92f, 0.6f);
            var np = v.AddComponent<NpcPlacement>();
            GreyboxKit.SetString(np, "npcId", npcId);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterFolder}/{npcId}_{name}.prefab");
            if (prefab != null)
            {
                v.GetComponent<MeshRenderer>().enabled = false;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, v.transform);
                model.transform.localScale = Vector3.one * 2f;                  // khối gốc thu nhỏ 0,5 nên bù lại
                model.transform.localPosition = new Vector3(0f, -1f, 0f);        // chân chạm đất
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);  // quay mặt về phía cổng
            }

            // Thân va chạm đi theo NPC, tách khỏi vùng chạm hội thoại.
            var body = new GameObject("Collision_PhysicalBody");
            body.transform.SetParent(v.transform, false);
            body.layer = LayerMask.NameToLayer(GameLayers.Npc);
            var capsule = body.AddComponent<CapsuleCollider>(); capsule.radius = 0.48f; capsule.height = 2f;

            // Vùng chạm trigger trên layer NPC để InteractionSensor thấy.
            var dialogue = npcId == "NPC01" ? DialogueDataBuilder.EnsureRowan() : npcId == "NPC02" ? DialogueDataBuilder.EnsureFelix() : null;
            if (dialogue == null) return;
            var sc = v.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 2.4f;
            GreyboxKit.SetRef(v.AddComponent<SevenDays.Presentation.Dialogue.NpcDialogueInteractable>(), "dialogue", dialogue);
        }

        // Ứng viên vị trí vật phẩm (2–3 điểm/nhóm; seed chọn 1 ở S5.6).
        static void Candidates(Ctx c, string group, params Vector2[] pts)
        {
            for (int i = 0; i < pts.Length; i++)
            {
                Anchor(c, AnchorKind.PickupCandidate, $"{group}_{i + 1}", pts[i].x, pts[i].y, 0.3f, group);
                GreyboxKit.Primitive(PrimitiveType.Sphere, $"CandMarker_{group}_{i + 1}", c.Sites, new Vector3(pts[i].x, 0.3f, pts[i].y), Vector3.one * 0.35f, "MAT_Interact", null, null, false);
            }
        }

        static void InteractPoint(Ctx c, string id, float x, float z) => Anchor(c, AnchorKind.InteractPoint, id, x, z);

        static void Label(Transform parent, string text, float y, float scale = 1f)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(parent.position.x, parent.position.y + y, parent.position.z);
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.text = text;
            tm.fontSize = 48;
            tm.characterSize = 0.12f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            go.AddComponent<SevenDays.Presentation.Interaction.WorldLabel>();
            // Giữ kích thước chữ không phụ thuộc scale cha.
            var ls = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(ls.x, 0.01f), 1f / Mathf.Max(ls.y, 0.01f), 1f / Mathf.Max(ls.z, 0.01f));
        }

        /// <summary>Lối đi: dải phẳng không collider, dẫn mắt người chơi từ cổng tới các địa điểm.</summary>
        static void Path(Ctx c, Vector2 from, Vector2 to, float width = 2f)
        {
            var d = to - from;
            var mid = (from + to) * 0.5f;
            GreyboxKit.Primitive(PrimitiveType.Cube, "Path", c.Env, new Vector3(mid.x, 0.02f, mid.y), new Vector3(width, 0.04f, d.magnitude + width * 0.5f), "MAT_WarmLight", null, new Vector3(0f, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 0f), false);
        }

        // ---------- BASE ----------
        // Cổng ở phía nam, cỗ máy ở phía bắc; mọi thứ nằm trong tầm 20 m quanh nhật ký.
        static void BuildBase(Ctx c)
        {
            Gate(c);
            for (int i = 0; i < 6; i++)
            {
                float x = -10 + i * 4f;
                string id = "M0" + (i + 1);
                var bay = GreyboxKit.Box("Bay_" + id, c.Sites, new Vector3(x, 1.25f, 8), new Vector3(3, 2.5f, 3), "MAT_Bronze");
                Label(bay.transform, id, 2.2f, 0.8f);
                var cam = Anchor(c, AnchorKind.CameraAnchor, id, x, 3.0f, 1.7f, "", new Vector3(12, 0, 0));
                var snap = Anchor(c, AnchorKind.SnapPoint, id, x, 5.9f, 1.3f);
                RepairBayFor(bay, id, x, cam.transform, snap.transform);
            }
            var ring = GreyboxKit.Primitive(PrimitiveType.Cylinder, "TeleportRing", c.Sites, new Vector3(0, 0.1f, 16), new Vector3(8, 0.1f, 8), "MAT_Lilac", GameLayers.WorldGeometry, null, false);
            Label(ring.transform, "VÒNG DỊCH CHUYỂN", 1.5f, 1f);

            var bench = Site(c, "BanGiaCong", -14, -6, 3, 1.4f, 1f, "MAT_Terracotta", "Bàn gia công");
            CraftBench(bench);
            Site(c, "Kho", 14, -8, 4, 2, 2, "MAT_DarkBrown", "Kho");
            // Bỏ bệ nghỉ ở căn cứ theo góp ý người chơi.

            Path(c, new Vector2(0, -c.R + 8f), new Vector2(0, 4));
            Path(c, new Vector2(-14, 4), new Vector2(13, 4));
            Path(c, new Vector2(0, -8), new Vector2(-12, -8));
        }

        static void CraftBench(GameObject bench)
        {
            var go = new GameObject("Interact_Craft");
            go.transform.SetParent(bench.transform.parent, false);
            go.transform.position = bench.transform.position;
            go.layer = LayerMask.NameToLayer(GameLayers.Interactable);
            var col = go.AddComponent<BoxCollider>(); col.isTrigger = true; col.size = new Vector3(4f, 2f, 3.4f);
            go.AddComponent<CraftBenchInteractable>();
        }

        // ---------- A01 ----------
        // Ba vòng theo GDD v3.4 §3.2: quảng trường và thư viện (học) → xưởng, bãi phế liệu, kho (tự tìm) → ngoại ô và bãi đá (ban đêm).
        static void BuildA01(Ctx c)
        {
            Gate(c);
            Site(c, "QuangTruong", 0, -12, 16, 16, 0.2f, "MAT_WarmLight", "Quảng trường");

            // Vòng 1: thư viện, Rowan
            Site(c, "ThuVien", -20, -8, 10, 8, 4, "MAT_Lilac", "Thư viện");
            BookShelf(c, "Shelf_B2_Book", -20, -13.2f, 2.4f, "Giá B2", EnsureBook01());
            InteractPoint(c, "Shelf_B2", -20, -14.4f);
            Npc(c, "NPC01", "Rowan", -12.5f, -14.5f, -15f, -17f);

            // Vòng 2: xưởng Felix, bãi phế liệu, kho
            Site(c, "XuongCheTao", 19, -10, 9, 8, 4, "MAT_Terracotta", "Xưởng Felix");
            Npc(c, "NPC02", "Felix", 18, -16f, 23.5f, -16f);
            Site(c, "BaiPheLieu", 17, -24, 12, 8, 0.2f, "MAT_Bronze", "Bãi phế liệu");
            GreyboxKit.Box("DongPheLieu_1", c.Sites, new Vector3(12.5f, 0.6f, -21.5f), new Vector3(1.6f, 1.2f, 1.6f), "MAT_DarkBrown");
            GreyboxKit.Box("DongPheLieu_2", c.Sites, new Vector3(18.5f, 0.5f, -26.5f), new Vector3(2f, 1f, 1.4f), "MAT_DarkBrown");
            // Năm mẫu phế liệu, phải tự quét; chỉ hai mẫu đủ cứng (GDD v3.4 §3.3, bậc 3).
            var scrap = new[] { new Vector2(13.5f, -26f), new Vector2(15.5f, -22f), new Vector2(21f, -27.5f), new Vector2(20.5f, -22f), new Vector2(22.5f, -24.5f) };
            for (int i = 0; i < scrap.Length; i++) Candidates(c, ScrapYard.Group(i), scrap[i]);
            Site(c, "KhoSauXuong", 27, 3, 6, 6, 3, "MAT_DarkBrown", "Kho sau xưởng");
            var shelf02 = BookShelf(c, "Shelf_BOOK02", 28.8f, -0.9f, 1.2f, "Sổ tay bảng điều khiển", EnsureBook02());
            var shelfSo = new SerializedObject(shelf02);
            shelfSo.FindProperty("requiredFlag").FindPropertyRelative("value").stringValue = VillageFlags.ShedOpened.Value;
            shelfSo.FindProperty("lockedReason").stringValue = "Cần mở cửa kho trước.";
            shelfSo.ApplyModifiedPropertiesWithoutUndo();
            ShedDoor(c, new Vector3(26.6f, 1f, -0.7f));
            InteractPoint(c, "BackStorage", 27, -1.5f);
            Candidates(c, "A01_COM04_1", new Vector2(25.5f, 8), new Vector2(29, 8));

            // Vòng 3: ngoại ô, bốn bụi quả phát sáng, bãi đá thấy được từ quảng trường
            Site(c, "NgoaiO", 0, 17, 36, 16, 0.1f, "MAT_Mint", "Ngoại ô");
            var bushes = new[] { new Vector2(-10, 13), new Vector2(-14, 18), new Vector2(9, 14), new Vector2(14, 18) };
            for (int i = 0; i < bushes.Length; i++)
                GreyboxKit.Box("BuiQua_" + (i + 1), c.Sites, new Vector3(bushes[i].x, 0.5f, bushes[i].y + 1.2f), new Vector3(1.6f, 1f, 1f), "MAT_GreenGray");
            Candidates(c, "A01_AUX01_1", bushes[0], bushes[1]);
            Candidates(c, "A01_AUX01_2", bushes[2], bushes[3]);
            Site(c, "BaiDa", 0, 28, 14, 6, 0.2f, "MAT_Lilac", "Bãi đá năng lượng");
            for (int i = 0; i < 5; i++)
                GreyboxKit.Box("DaLon_" + (i + 1), c.Sites, new Vector3(-6f + i * 3f, 1f + (i % 2) * 0.6f, 31.5f), new Vector3(0.9f, 2f + (i % 2) * 1.2f, 0.9f), "MAT_Lilac", GameLayers.WorldGeometry, new Vector3(0f, 20f * i, 8f * (i % 2 == 0 ? 1 : -1)));
            // Bốn mẫu đá A, B, D, E; D sáng nhất nằm ngay lối vào (GDD v3.4 §3.3, bậc 5).
            foreach (var (name, x, z) in StoneSamples) Candidates(c, "A01_MAT04_" + name, new Vector2(x, z));

            Path(c, new Vector2(0, -c.R + 8f), new Vector2(0, 8));
            Path(c, new Vector2(-8, -14.5f), new Vector2(-20, -14.5f));
            Path(c, new Vector2(8, -15.5f), new Vector2(24, -15.5f));
            Path(c, new Vector2(24.5f, -15.5f), new Vector2(24.5f, -2));
            Path(c, new Vector2(17, -15.5f), new Vector2(17, -20));
            Path(c, new Vector2(1, -30), new Vector2(11, -25), 1.2f);   // lối tắt từ cổng ra bãi phế liệu
        }

        // Nhóm ứng viên → vật phẩm (GDD v3.4 §3.3). Một MAT01 (Q01), COM03 ×2 và CON01 (Q02), CON02 (đổi quả) do Felix đưa nên không nằm ở đây.
        struct Pick
        {
            public string group, item, variant, flag, reason; public bool night; public int strength; public float wake;
            public Pick(string g, string i) { group = g; item = i; variant = flag = reason = ""; night = false; strength = 0; wake = 0f; }
        }

        static IEnumerable<Pick> PickupTable()
        {
            for (int i = 0; i < ScrapYard.Strengths.Length; i++) yield return new Pick(ScrapYard.Group(i), "MAT01") { strength = ScrapYard.Strengths[i] };
            yield return new Pick(VillageFlags.ShedChipGroup, "COM04") { flag = VillageFlags.ShedOpened.Value, reason = "Cần mở cửa kho trước." };
            yield return new Pick("A01_AUX01_1", "AUX01") { night = true };
            yield return new Pick("A01_AUX01_2", "AUX01") { night = true };
            foreach (var (name, _, _) in StoneSamples)
                yield return new Pick("A01_MAT04_" + name, "MAT04") { variant = name, flag = StoryFlags.R04Done.Value, reason = "Đá chưa phát sáng. Chưa phải lúc.", wake = 10f };
        }

        static PickupGroupCatalog EnsurePickupCatalog()
        {
            string path = $"{ItemFolder}/PickupGroupCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<PickupGroupCatalog>(path);
            if (cat == null) { cat = ScriptableObject.CreateInstance<PickupGroupCatalog>(); AssetDatabase.CreateAsset(cat, path); }
            var so = new SerializedObject(cat);
            var arr = so.FindProperty("entries");
            var table = new List<Pick>(PickupTable());
            arr.arraySize = table.Count;
            for (int i = 0; i < table.Count; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                var t = table[i];
                e.FindPropertyRelative("group").stringValue = t.group;
                e.FindPropertyRelative("item").stringValue = t.item;
                e.FindPropertyRelative("amount").intValue = 1;
                e.FindPropertyRelative("nightOnly").boolValue = t.night;
                e.FindPropertyRelative("variant").stringValue = t.variant;
                e.FindPropertyRelative("requireFlag").stringValue = t.flag;
                e.FindPropertyRelative("lockedReason").stringValue = t.reason;
                e.FindPropertyRelative("strength").intValue = t.strength;
                e.FindPropertyRelative("wakeSeconds").floatValue = t.wake;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            return cat;
        }

        const string ItemFolder = "Assets/_Project/Data/Items";

        // ---------- dữ liệu & Persistent (S4.5) ----------
        static void EnsureArea(string id, string display, string scene, bool hub)
        {
            string path = $"{AreaDataFolder}/Area_{id}.asset";
            var def = AssetDatabase.LoadAssetAtPath<AreaDefinition>(path);
            if (def == null) { def = ScriptableObject.CreateInstance<AreaDefinition>(); AssetDatabase.CreateAsset(def, path); }
            var so = new SerializedObject(def);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = display;
            so.FindProperty("sceneName").stringValue = scene;
            so.FindProperty("isHub").boolValue = hub;
            SetFlags(so.FindProperty("openFlags"), new string[0]);
            // Cổng căn cứ bật khi xong R05 (GDD v3.4 §5.2).
            SetFlags(so.FindProperty("departureFlags"), hub ? new[] { "R05Completed" } : new string[0]);
            so.FindProperty("departureLockedReason").stringValue = hub ? "Cần tháo lõi cũ trong quả cầu năng lượng trên cỗ máy." : "";
            so.FindProperty("lockedReason").stringValue = "";
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(def);
        }

        static void SetFlags(SerializedProperty arr, string[] names)
        {
            arr.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                arr.GetArrayElementAtIndex(i).FindPropertyRelative("value").stringValue = names[i];
        }

        static void WirePersistent()
        {
            var scene = EditorSceneManager.OpenScene(PersistentSceneBuilder.PersistentPath, OpenSceneMode.Single);
            var mgr = Object.FindFirstObjectByType<AreaManager>();
            var so = new SerializedObject(mgr);
            var arr = so.FindProperty("areas");
            string[] ids = { "BASE", "A01" };
            arr.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
                arr.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AreaDefinition>($"{AreaDataFolder}/Area_{ids[i]}.asset");
            so.FindProperty("startArea").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AreaDefinition>($"{AreaDataFolder}/Area_BASE.asset");
            so.ApplyModifiedPropertiesWithoutUndo();

            // Bảng nhóm vị trí → vật phẩm (S6.2) nối vào GameRoot.
            var pickupCat = EnsurePickupCatalog();
            pickupCat = AssetDatabase.LoadAssetAtPath<PickupGroupCatalog>($"{ItemFolder}/PickupGroupCatalog.asset");
            var gr = Object.FindFirstObjectByType<SevenDays.Presentation.GameRoot>();
            if (gr != null)
            {
                var gso = new SerializedObject(gr);
                gso.FindProperty("pickupCatalog").objectReferenceValue = pickupCat;
                gso.FindProperty("dayEventCatalog").objectReferenceValue = DayEventDataBuilder.Ensure();
                gso.FindProperty("repairCatalog").objectReferenceValue = RepairDataBuilder.Ensure();
                gso.FindProperty("skyMaterial").objectReferenceValue = ArtLighting.EnsureSky();
                gso.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(PersistentSceneBuilder.PersistentPath, true) };
            foreach (var id in ids) list.Add(new EditorBuildSettingsScene($"{SceneFolder}/Area_{id}.unity", true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
