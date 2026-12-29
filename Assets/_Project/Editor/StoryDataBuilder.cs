using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation;
using SevenDays.Presentation.Dialogue;
using SevenDays.Presentation.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Dựng dữ liệu và vật thể của cốt truyện (GDD v3.4 chương 7–9): nhật ký, trang rời, sổ khách, câu thoại, bốn kết thúc, thẻ tri thức,
    /// Nolan ở căn cứ, cần khởi động. Chỉ tạo lại gốc "Story" của chính nó trong Area_BASE và Area_A01, không đụng phần còn lại của scene.
    /// Dựng lại map bằng menu Maps thì phải chạy lại menu này. Chạy lại được nhiều lần; ảnh nền gán tay trong StoryCatalog được giữ. Menu: SevenDays/Build/Story.
    /// </summary>
    public static class StoryDataBuilder
    {
        const string Folder = "Assets/_Project/Data/Story", SceneFolder = "Assets/_Project/Scenes/";
        const string CatalogPath = Folder + "/StoryCatalog.asset", RootName = "Story";

        [MenuItem("SevenDays/Build/Story (nhật ký, đồng hồ, kết thúc)")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            GreyboxKit.EnsureFolder(Folder);
            GreyboxMaterials.EnsureAll();
            EnsureCatalog(); EnsureDiary(); EnsurePage1(); EnsurePage2(); EnsureGuestBook();
            UiArtImporter.Configure();
            DialogueDataBuilder.EnsureRowan(); DialogueDataBuilder.EnsureFelix(); DialogueDataBuilder.EnsureNolan();
            ApplyArt();
            AssetDatabase.SaveAssets();

            PlaceBase();
            PlaceVillage();
            WirePersistent();
            Debug.Log("[SevenDays] Đã dựng dữ liệu cốt truyện và gắn vào Area_BASE, Area_A01, Persistent.");
        }

        /// <summary>Chỉ ghi lại chữ (thoại, tài liệu, kết thúc) vào dữ liệu; không mở và không dựng lại scene nào.</summary>
        [MenuItem("SevenDays/Build/Story text (chỉ thoại và tài liệu)")]
        public static void BuildTexts()
        {
            EnsureCatalog(); EnsureDiary(); EnsurePage1(); EnsurePage2(); EnsureGuestBook();
            DialogueDataBuilder.EnsureRowan(); DialogueDataBuilder.EnsureFelix(); DialogueDataBuilder.EnsureNolan();
            AssetDatabase.SaveAssets();
            Debug.Log("[SevenDays] Đã ghi lại thoại và tài liệu.");
        }

        // ---------- scene ----------

        static void PlaceBase()
        {
            var scene = EditorSceneManager.OpenScene(SceneFolder + "Area_BASE.unity", OpenSceneMode.Single);
            var root = NewRoot();

            var desk = GreyboxKit.Box("DiaryDesk", root, new Vector3(0f, 0.35f, 0.4f), new Vector3(1.2f, 0.7f, 0.7f), "MAT_DarkBrown");
            Readable(root, "Diary", new Vector3(0f, 0.75f, 0.4f), "Doc_Diary", "MAT_WarmGold");
            desk.isStatic = true;

            // Cần khởi động nằm cạnh bảng điều khiển trên cỗ máy liền khối (GDD v3.4 §5.5, mục 6).
            var lever = Trigger(root, "LaunchLever", MachineBuilder.LeverPosition, MachineBuilder.LeverRadius);
            GreyboxKit.Primitive(PrimitiveType.Cube, "Base", lever.transform, new Vector3(0f, -0.35f, 0f), new Vector3(0.7f, 0.5f, 0.5f), "MAT_Bronze", null, null, false);
            GreyboxKit.Primitive(PrimitiveType.Cylinder, "Handle", lever.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.08f, 0.35f, 0.08f), "MAT_WarmGold", null, new Vector3(0f, 0f, 20f), false);
            GreyboxKit.Primitive(PrimitiveType.Sphere, "Knob", lever.transform, new Vector3(-0.13f, 0.55f, 0f), Vector3.one * 0.2f, "MAT_Terracotta", null, null, false);
            lever.AddComponent<LaunchLeverInteractable>();

            var nolan = Trigger(root, "Nolan", new Vector3(13.5f, 0f, 2f), 1.8f);
            nolan.layer = LayerMask.NameToLayer(GameLayers.Npc);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/NPC04_Nolan.prefab");
            if (prefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, nolan.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.Euler(0f, 215f, 0f);
            }
            else Debug.LogWarning("[StoryDataBuilder] Không thấy NPC04_Nolan.prefab, Nolan sẽ không có hình.");
            GreyboxKit.SetRef(nolan.AddComponent<NpcDialogueInteractable>(), "dialogue", DialogueDataBuilder.EnsureNolan());
            nolan.AddComponent<NolanPresence>();   // hồi 1–2 ban đêm vắng mặt (§8.3)

            EditorSceneManager.SaveScene(scene);
        }

        static void PlaceVillage()
        {
            var scene = EditorSceneManager.OpenScene(SceneFolder + "Area_A01.unity", OpenSceneMode.Single);
            var root = NewRoot();
            Readable(root, "TornPage", new Vector3(25.2f, 0.15f, -0.9f), "Doc_Page1", "MAT_WarmLight", VillageFlags.ShedOpened.Value);   // kẹt sau kệ trong kho (§7.2)
            FelixQuest(root, "Q01_SampleTable", new Vector3(15.2f, 0.45f, -15.1f), FelixQuestInteractable.Kind.SampleTable, "MAT_Bronze");
            FelixQuest(root, "Q02_SwitchBox", new Vector3(21.6f, 0.45f, -15.1f), FelixQuestInteractable.Kind.SwitchBox, "MAT_Terracotta");
            GreyboxKit.Box("GuestBookStand", root, new Vector3(-16.2f, 0.35f, -13f), new Vector3(0.7f, 0.7f, 0.5f), "MAT_DarkBrown");
            Readable(root, "GuestBook", new Vector3(-16.2f, 0.75f, -13f), "Doc_GuestBook", "MAT_WarmGold");      // cạnh giá B2
            VillageClock(root);
            EditorSceneManager.SaveScene(scene);
        }

        static void WirePersistent()
        {
            var scene = EditorSceneManager.OpenScene(PersistentSceneBuilder.PersistentPath, OpenSceneMode.Single);
            var root = Object.FindFirstObjectByType<GameRoot>();
            if (root == null) { Debug.LogError("[StoryDataBuilder] Persistent không có GameRoot."); return; }
            GreyboxKit.SetRef(root, "storyCatalog", AssetDatabase.LoadAssetAtPath<StoryCatalog>(CatalogPath));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static Transform NewRoot()
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            return new GameObject(RootName).transform;
        }

        static GameObject Trigger(Transform parent, string name, Vector3 position, float radius)
        {
            var go = GreyboxKit.Child(name, parent, position);
            go.layer = LayerMask.NameToLayer(GameLayers.Interactable);
            var c = go.AddComponent<SphereCollider>(); c.isTrigger = true; c.radius = radius;
            return go;
        }

        static void Readable(Transform parent, string name, Vector3 position, string documentId, string material, string requiredFlag = "")
        {
            var go = Trigger(parent, name, position, 1.6f);
            GreyboxKit.Primitive(PrimitiveType.Cube, "Paper", go.transform, Vector3.zero, new Vector3(0.34f, 0.05f, 0.46f), material, null, new Vector3(0f, 12f, 0f), false);
            var doc = go.AddComponent<DocumentInteractable>();
            GreyboxKit.SetRef(doc, "document", AssetDatabase.LoadAssetAtPath<DocumentDefinition>($"{Folder}/{documentId}.asset"));
            if (string.IsNullOrEmpty(requiredFlag)) return;
            var so = new SerializedObject(doc);
            so.FindProperty("requiredFlag").FindPropertyRelative("value").stringValue = requiredFlag;
            so.FindProperty("lockedReason").stringValue = "Cần mở cửa kho trước.";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Hai kim trên mặt đồng hồ tháp làng (mặt hướng về cổng, phía nam) và hiện tượng đêm cuối (GDD v3.4 §4.2): kim chạy ngược, đêm
        /// "ngày 3" thì đứng im; bóng Casper đi chậm nửa nhịp. Vị trí mặt đồng hồ đo từ mesh SM_A01_03_Clocktower.
        /// </summary>
        static void VillageClock(Transform parent)
        {
            var go = GreyboxKit.Child("LastNight_ClockHands", parent, new Vector3(0f, ClockFaceY, -13.585f));
            // Đĩa kem dày, áp sát mặt đồng hồ: phủ kín cặp kim đắp nổi có sẵn trên tháp, để chỉ còn hai kim chuyển động.
            GreyboxKit.Primitive(PrimitiveType.Cylinder, "FaceCover", go.transform, new Vector3(0f, 0f, 0.115f), new Vector3(ClockCoverDiameter, 0.085f, ClockCoverDiameter), "MAT_WarmLight", null, new Vector3(90f, 0f, 0f), false);
            var minute = Hand(go.transform, "MinuteHand", 0.62f, 0.05f);
            var hour = Hand(go.transform, "HourHand", 0.42f, 0.07f);
            var ph = go.AddComponent<LastNightPhenomenon>();
            var so = new SerializedObject(ph);
            so.FindProperty("hourHand").objectReferenceValue = hour;
            so.FindProperty("minuteHand").objectReferenceValue = minute;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        const float ClockFaceY = 6.68f, ClockCoverDiameter = 1.15f;   // đo trên ảnh chụp mặt đồng hồ

        static Transform Hand(Transform parent, string name, float length, float width)
        {
            var pivot = GreyboxKit.Child(name, parent).transform;   // trục kim ở tâm mặt đồng hồ
            GreyboxKit.Primitive(PrimitiveType.Cube, "Blade", pivot, new Vector3(0f, length * 0.5f, 0f), new Vector3(width, length, 0.03f), "MAT_BlackBrown", null, null, false);
            return pivot;
        }

        /// <summary>Bàn mẫu (Q01) hoặc hộp điều khiển (Q02) trước xưởng Felix (GDD v3.4 §3.3).</summary>
        static void FelixQuest(Transform parent, string name, Vector3 position, FelixQuestInteractable.Kind kind, string material)
        {
            var go = Trigger(parent, name, position, 1.3f);
            GreyboxKit.Primitive(PrimitiveType.Cube, "Body", go.transform, Vector3.zero, kind == FelixQuestInteractable.Kind.SampleTable ? new Vector3(1.2f, 0.9f, 0.6f) : new Vector3(0.6f, 0.5f, 0.5f), material, null, null, false);
            var q = go.AddComponent<FelixQuestInteractable>();
            var so = new SerializedObject(q);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- hình 2D (Assets/_Project/Art/UI) ----------

        /// <summary>Gắn nền giấy, chữ viết tay, bức ký họa. Thiếu file nào thì chỗ đó giữ nền mặc định.</summary>
        static void ApplyArt()
        {
            var paper = UiArtImporter.Texture("05_Papers/Torn_Blank");
            var hand = AssetDatabase.LoadAssetAtPath<Font>(UiArtImporter.FontFolder + "/PatrickHand-Regular.ttf");
            foreach (var doc in new[] { "Doc_Diary", "Doc_Page1", "Doc_Page2", "Doc_GuestBook" })
                AssetDatabase.LoadAssetAtPath<DocumentDefinition>($"{Folder}/{doc}.asset")?.EditorSetLook(paper, hand);
            AssetDatabase.LoadAssetAtPath<DocumentDefinition>(Folder + "/Doc_Diary.asset")?.EditorSetBook(
                UiArtImporter.Texture("05_Papers/Diary_Book"), UiArtImporter.Texture("05_Papers/Diary_Torn"), UiArtImporter.Texture("05_Papers/Diary_Page"));

            var catalog = AssetDatabase.LoadAssetAtPath<StoryCatalog>(CatalogPath);
            if (catalog == null) return;
            catalog.EditorSetLoosePages(AssetDatabase.LoadAssetAtPath<DocumentDefinition>(Folder + "/Doc_Page1.asset"), AssetDatabase.LoadAssetAtPath<DocumentDefinition>(Folder + "/Doc_Page2.asset"));
            var sequences = catalog.Sequences;
            foreach (var s in sequences)
            {
                if (s.pages == null || s.pages.Length == 0) continue;
                if (s.id == StoryIds.ConfrontUnaware && s.pages.Length > 2) s.pages[2].image = UiArtImporter.Texture("08_Story/Sketch_Caption");
            }
            EditorUtility.SetDirty(catalog);
        }

        // ---------- dữ liệu ----------

        static T Asset<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
            return a;
        }

        static DocumentPage D(string heading, string body, string flag = "") => new DocumentPage { heading = heading, body = body, requiredFlag = flag };

        static void EnsureDiary()
        {
            Asset<DocumentDefinition>(Folder + "/Doc_Diary.asset").EditorSet("DOC_DIARY", "nhật ký", StoryFlags.DiaryRead.Value,
                "", new[]
                {
                    D("12/3", "Mình vừa mua được một cỗ máy có thể dịch chuyển qua các địa điểm! Người bán bảo nó là sắt vụn. Hay quá, không biết nó có chạy được không."),
                    D("20/3", "Thử lần đầu: ngọn đồi sau thị trấn, chỗ mình thuộc từng gốc cây. Đến được thật. Chân vẫn còn run."),
                    D("2/4", "Lần này đi xa hơn: thung lũng Lumen. Có một ngôi làng bỏ hoang, đồng hồ ở quảng trường đã chết. Sau làng có bãi đá phát sáng, mình nhặt một viên. Trong thư viện còn một quyển sách chép tay về cỗ máy đi tới vũ trụ song song. Nguyên lý giống máy của mình đến kỳ lạ."),
                    D("9/4", "Nếu bẻ cong được không gian để nối hai địa điểm, thì sao không nối được hai thế giới? Bắt đầu cải tiến thôi."),
                    D("30/4", "Cỗ máy hoàn thiện được 70% rồi. Vẫn không chạy. Thiếu năng lượng."),
                    D("11/5", "Sao la bàn cứ xoay mãi mà không hoạt động nhỉ?! Mình điên mất thôi."),
                    D("14/5", "Viên đá ở Lumen! Năng lượng của nó rất tốt. Lắp vào thì la bàn đứng im. MÁY CHẠY RỒI!!!"),
                    D("15/5", "Đã thử. Thật sự đến được. Bầu trời khác màu, nhưng có một tiệm bánh y hệt tiệm gần nhà, chỉ là biển hiệu viết ngược."),
                    D("3/6", "Tín hiệu về nhà giảm đều, mỗi ngày một phần bảy. Hết bảy ngày là mất. Tọa độ về nhà nằm trong đồng hồ, đừng để nó rời tay. Nhớ kỹ: BẢY NGÀY."),
                    D("20/6", "Mình ở lại tới đêm thứ bảy. Đồng hồ đứng im. Bóng của mình chậm hơn mình nửa nhịp. Mình thấy chính mình đứng bên kia đường. Về được là nhờ may mắn. Không bao giờ nữa."),
                    D("1/7", "Mai bọn mình đi. Chuyến xa nhất từ trước tới nay. Mong là sẽ thành công."),
                    new DocumentPage { heading = "", body = "", requiredFlag = "", torn = true },
                });
        }

        static void EnsurePage1()
        {
            Asset<DocumentDefinition>(Folder + "/Doc_Page1.asset").EditorSet("DOC_PAGE1", "tờ giấy bị xé", StoryFlags.Page1.Value,
                "Casper: Chữ của mình. Nhưng… “cậu ấy” là ai?", new[] { D("28/6", Page1Text) });
        }

        static void EnsurePage2()
        {
            Asset<DocumentDefinition>(Folder + "/Doc_Page2.asset").EditorSet("DOC_PAGE2", "tờ giấy Rowan đưa", StoryFlags.Page2.Value,
                "", new[] { D("Ngày thứ 4 ở đây", "Truyền dẫn, làm mát, định vị: xong. Tối nay chạy thử. Lõi: P 80, K 95 nhiệt đẹp nhưng ổn định tụt. ĐỪNG DÙNG. Phải hạ K xuống. Nolan cứ hỏi máy có chạy được với một người không. Đồng hồ phải luôn ở trên tay mình, không có nó thì máy không biết đường về.") });
        }

        static void EnsureGuestBook()
        {
            Asset<DocumentDefinition>(Folder + "/Doc_GuestBook.asset").EditorSet("DOC_GUESTBOOK", "sổ khách thư viện", StoryFlags.GuestBook.Value,
                "Casper: Hai người lạ? Sao Rowan không kể gì nhỉ.", new[] { D("Bốn ngày trước", "Hai người lạ từ trên trời xuống.") });
        }

        const string Page1Text = "Cãi nhau với cậu ấy cả tối. Mình nói chuyến này là chuyến cuối, về nhà mình sẽ tháo máy. Cậu ấy im rất lâu, rồi cười: ‘Ừ, nghe cậu.’";

        static StoryLine L(string id, string text) => new StoryLine { id = id, text = text };
        static StoryPage G(string heading, string body) => new StoryPage { heading = heading, body = body };
        static StorySequence S(string id, params StoryPage[] pages) => new StorySequence { id = id, pages = pages };
        static KnowledgeCard K(string ending, string title, string body) => new KnowledgeCard { endingId = ending, title = title, body = body };

        static void EnsureCatalog()
        {
            const string dawnTitle = "Bình minh thứ tám";
            var lines = new[]
            {
                L(StoryIds.OilSpill, "Cạch! Máy rung một nhịp. Casper: Ối, dầu! (Cậu tháo đồng hồ, đặt xuống bàn.)"),
                L(StoryIds.OilWet, "Casper: Còn dính dầu, để ráo đã."),
                L(StoryIds.OilMark, "Casper: Mình để nó ở đây mà?"),
                L(StoryIds.WatchMissing, "Đồng hồ không ở trên tay."),
                L(StoryIds.AfterR04, "Nolan: Bàn dính đầy dầu rồi, để tôi dọn cho.\nNolan: Giờ chỉ thiếu lõi mới thôi. Ngoài bãi đá có loại phát sáng đấy, cầm máy đo của mình mà chọn."),
                L(StoryIds.BareWrist, "Casper: Cổ tay trái cứ thấy trống trống."),
                L(StoryIds.GateForgot, "Casper: Hình như mình quên gì đó."),
                L(StoryIds.SlotEmpty, "KHE ĐỊNH VỊ TRỐNG: CẦN ĐỒNG HỒ"),
                L(StoryIds.SlotNumbers, "Nolan: Trong sổ tay tôi ghi P 80, K 95. Cứ thế mà chạy."),
                L(StoryIds.SlotBait, "Nolan: Đừng rút đồng hồ ra, mất hết dữ liệu đấy. Cậu qua gọi Rowan với Felix đi, mình trông cho."),
                L(StoryIds.SlotCooling, "LÀM NGUỘI: {0} GIÂY"),
                L(StoryIds.TruthWait, "Casper: Chưa phải lúc. Phải sửa xong máy đã."),
                L(StoryIds.MachineLog, "HÀNH KHÁCH: 2"),
                L(StoryIds.LaunchAsk, "Cỗ máy đã sẵn sàng. Nolan đứng bên cạnh, không nói gì."),
                L(StoryIds.CardFooter, "Lý thuyết có thật. Cỗ máy thì chưa."),
                L(StoryIds.NolanIntro, "Nolan: Tôi là Nolan, đi khảo sát quanh đây thôi. Thấy có ánh sáng lạ nên tôi chạy tới. Máy móc thì tôi cũng biết chút ít, để tôi giúp cậu một tay!"),
                L(StoryIds.R19Note, "Nolan: Tờ giấy đó à? Chắc của chủ cũ để lại."),
                L(StoryIds.ActOneCheer, "Nolan: Khéo tay thật!|Nolan: Đúng là cậu có khác."),
                L(StoryIds.M01On, "Nolan: Nghe tiếng máy kìa… Êm thật đấy."),
                L(StoryIds.M05Flash, "Nolan: Hai à? Chắc nó đếm cả tôi đấy."),
                L(StoryIds.ShedVisited, "Nolan: Vào kho rồi à? Áo cậu dính đầy mạng nhện kìa."),
                L(StoryIds.Day3Hurry, "Nolan: Nhanh lên! Hết giờ rồi!\nCasper: Còn tận năm ngày mà?\nNolan: …Ừ. Ừ, tất nhiên."),
                L(StoryIds.Q01Hint, "Felix: Lấy tấm sáng bóng nhất ấy, chắc chắn là cứng nhất!"),
                L(StoryIds.Q01Wrong, "Felix: …Ơ, cứng mà giòn thế này à? Hình như sổ tay ở thư viện có ghi đấy."),
                L(StoryIds.Q01Soft, "Felix: Cong rồi à? Tấm đó mềm quá mà. Chọn tấm khác đi."),
                L(StoryIds.Q01TakeShiny, "Felix: Đấy, tôi bảo mà. Cứng nhất đấy!"),
                L(StoryIds.Q01TakeSoft, "Felix: Lấy tấm đó à? Ừ, cứ cầm về làm thử xem."),
                L(StoryIds.Q01Cracked, "Casper: (Rắc! Tấm kim loại nứt đôi.)\nCasper: Cứng thế mà giòn quá…"),
                L(StoryIds.Q01Bent, "Casper: (Tấm kim loại cong vẹo.)\nCasper: Mềm thế này thì làm sao được…"),
                L(StoryIds.Q01Right, "Felix: Tấm đó tốt đấy. Cầm lấy mà làm bánh răng."),
                L(StoryIds.Q02Hint, "Felix: Hộp này hỏng mấy hôm nay. Sửa được thì hai công tắc là của cậu."),
                L(StoryIds.Q02Done, "Felix: Chạy rồi! Đây, hai công tắc và hợp chất liên kết. Chìa kho sau xưởng nữa, cần gì cứ vào lấy."),
                L(StoryIds.MissedHeading, "Những điều đã ở ngay trước mắt"),
            };
            var sequences = new[]
            {
                // GDD v3.4 §6.1–6.2: khoảng 75 giây trước khi người chơi được điều khiển.
                S(StoryIds.Opening,
                    G("", "(Màn hình tối đen. Tiếng ù tai.)\n\n(Tiếng bước chân tới gần.)"),
                    G("", "(Đôi mắt mở ra, khép lại, rồi mở hẳn. Trần nhà mờ rồi rõ dần.)"),
                    G("Nolan", "Này. Này, cậu nghe thấy tôi không?"),
                    G("", "Cậu ngồi dậy."),
                    G("Nolan", "Ồ, cậu tỉnh rồi à!"),
                    G("Casper", "Xin lỗi… Đây là đâu vậy?"),
                    G("Nolan", "Giữa đồng không mông quạnh. Bên kia mới có một ngôi làng nhỏ.\nCậu có nhớ gì không?"),
                    G("Casper", "…Không. Tôi không nhớ gì cả."),
                    G("Nolan", "Không sao, cứ từ từ. Tôi thấy cậu ngất ở cạnh một cỗ máy."),
                    G("Casper", "Cỗ máy?"),
                    G("Nolan", "Đúng vậy. Đi được không, Casper? Tôi dẫn cậu ra xem."),
                    G("", "(Ngoài trời, một cỗ máy lớn. Ba phần sáng đèn, ba phần tối.)")),
                // §6.3: đọc xong nhật ký trên bàn sửa chữa.
                S(StoryIds.AfterDiary,
                    G("Casper", "(Mấy trang cuối rách mất rồi. Chắc lúc rơi xuống.)"),
                    G("Casper", "(Hình như thất bại rồi. Vậy đây là… nơi mình định đến sao?)"),
                    G("Casper", "Trong này ghi… hết bảy ngày là không về được nữa."),
                    G("Nolan", "Cậu mới ngất có một đêm thôi, còn đủ bảy ngày. Kịp mà!")),
                // Lắp xong lõi khi Nolan đang giữ đồng hồ: cái cớ để Casper rời căn cứ (§9.1).
                S(StoryIds.Invite,
                    G("Nolan", "Sắp xong rồi! Còn mỗi bước hiệu chỉnh thôi."),
                    G("Nolan", "Cậu sang làng mời Rowan với Felix tới xem đi. Họ giúp cậu bao nhiêu, phải để họ thấy lúc nó chạy chứ!"),
                    G("Casper", "Ừ nhỉ, không có họ thì mình chẳng sửa nổi.")),
                S(StoryIds.ConfrontKnown,
                    G("Nolan", "…Cậu không tin mình à?"),
                    G("", "Casper không trả lời. Cậu đưa trang nhật ký ra. Nolan thôi cười."),
                    G("Nolan", "Cậu định tháo nó. Sáu năm của chúng ta, cậu định tháo nó ra như sắt vụn."),
                    G("Nolan", "Mình chỉ muốn đi tiếp thôi. Có bán bản vẽ cũng được, miễn là còn đi. Cậu thì chỉ muốn về."),
                    G("", "Casper đeo lại đồng hồ.")),
                S(StoryIds.ConfrontUnaware,
                    G("Nolan", "…Cậu không tin mình à?"),
                    G("", "Nolan giằng lấy đồng hồ. Ba lô của anh ta rơi xuống, một tờ giấy bay ra."),
                    G("Tờ giấy", "Một bức ký họa hai người đứng cạnh cỗ máy: “Nolan & Casper, ngày máy chạy.”"),
                    G("Casper", "Cậu… biết mình từ trước?"),
                    G("Nolan", "Sáu năm rồi, Casper."),
                    G("", "Nolan buông tay. Casper đeo lại đồng hồ.")),
                S(EndingRules.Code(EndingId.LeftBehind),
                    G("", "Một cột sáng bốc lên sau lưng."),
                    G("", "Casper chạy về. Chỉ còn một vết cháy tròn trên cỏ."),
                    new StoryPage { flipDay = true },   // "Ngày thứ ba", số 3 lật thành 7 (§9.5)
                    G("", "Rowan tới, lặng lẽ đưa cho cậu một tờ giấy.\n\n“Đồng hồ phải luôn ở trên tay mình, không có nó thì máy không biết đường về.”"),
                    G("", "Casper nhìn cổ tay trống. Rồi cậu mở sổ, viết: “Ngày 1.”"),
                    G(dawnTitle, "Casper ngồi một mình cạnh vết cháy tròn trên cỏ.")),
                S(EndingRules.Code(EndingId.Stranded),
                    G("Tín hiệu: 0 %", "Cỗ máy tắt dần, từng bóng đèn một."),
                    G("", "Hai người ngồi cạnh cỗ máy, không ai nói gì."),
                    G("Nolan", "…Tôi chỉ định mượn nó thôi."),
                    G(dawnTitle, "Hai người ngồi cách xa nhau. Cỗ máy tắt ở giữa.")),
                S(EndingRules.Code(EndingId.AloneHome),
                    G("", "Casper gạt cần. Nolan lùi lại một bước, không ngăn."),
                    G("", "Casper về tới nhà. Trong ba lô Nolan để lại có một bức ký họa hai người."),
                    G("", "Cậu vừa làm đúng điều Nolan định làm với mình."),
                    G(dawnTitle, "Phòng nghiên cứu ở nhà. Hai chiếc ghế, một chiếc trống.")),
                S(EndingRules.Code(EndingId.TogetherHome),
                    G("Casper", "Lên đi, Nolan."),
                    G("", "Nolan đứng sững."),
                    G("", "Cả hai về tới nhà. Casper trao cho Nolan chiếc cờ lê.\n\n“Cậu tháo con ốc đầu tiên đi.”"),
                    G("", "Nhật ký có trang mới: “Ngày 1. Bọn mình về rồi.”"),
                    G(dawnTitle, "Phòng nghiên cứu ở nhà. Hai người, cửa sổ mở.\n\nNgày đầu tiên")),
            };
            var cards = new[]
            {
                K("SE", "Einstein–Rosen Bridge", "Năm 1935, Einstein và Rosen mô tả một “cây cầu” nối hai vùng không–thời gian. Nhưng cây cầu ấy sập trước khi ánh sáng kịp đi qua. Có những cánh cửa đóng lại nhanh hơn ta tưởng."),
                K("BE", "Traversable Wormhole", "Muốn giữ một lỗ sâu luôn mở, cần “exotic matter” mang năng lượng âm. Chưa ai tìm thấy đủ để làm việc đó. Viên đá của Casper cũng chỉ cầm cự được bảy ngày."),
                K("NE", "Many-Worlds Interpretation", "Theo Hugh Everett (1957), mọi khả năng lượng tử đều xảy ra, mỗi khả năng ở một thế giới. Có lẽ ở đâu đó, một Casper khác đã nói: “Lên đi, Nolan.”"),
                K("GE", "Brane Cosmology", "Vũ trụ của ta có thể là một tấm màng trong không gian nhiều chiều hơn, nằm cạnh những tấm màng khác. Rất gần nhau, chỉ là không chạm tới được."),
            };
            Asset<StoryCatalog>(CatalogPath).EditorSet(lines, sequences, cards);
        }
    }
}
