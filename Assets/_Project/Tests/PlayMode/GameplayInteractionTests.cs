#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using SevenDays.Presentation.Player;
using SevenDays.Presentation.Repair;
using SevenDays.Presentation.SaveSystem;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SevenDays.Tests.PlayMode
{
    public class GameplayInteractionTests
    {
        Keyboard keyboard;
        Mouse mouse;
        Scene original;
        string save;
        AreaManager areas;
        InputSettings.EditorInputBehaviorInPlayMode oldInput;
        ServiceRegistry Services => GameContext.Services;

        [UnitySetUp]
        public IEnumerator StartGame()
        {
            original = SceneManager.GetActiveScene();
            save = Path.Combine(Application.temporaryCachePath, "interaction-" + System.Guid.NewGuid() + ".json");
            SceneManager.sceneLoaded += RedirectSave;
            // Editor không được focus khi chạy test: buộc mọi đầu vào vào Game view như CollisionAuditTests.
            oldInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return SceneManager.LoadSceneAsync("Persistent", LoadSceneMode.Additive);
            areas = Object.FindFirstObjectByType<AreaManager>();
            ListenOnlyToTestDevices();
            yield return WaitForArea("BASE");
            // Đoạn mở đầu (GDD v3.4 §6) chiếm màn hình khi vào lượt mới: bỏ qua để kiểm phần chơi.
            yield return null;
            yield return null;   // menu chính mở ở khung hình đầu
            if (Services.TryGet(out SevenDays.Presentation.Story.MainMenu menu)) menu.StartNew();
            if (Services.TryGet(out SevenDays.Presentation.Story.StoryDirector story)) story.SkipPrologue();
            yield return null; yield return null;
            if (Services.Get<GameStateStack>().Current == GameState.Cutscene)
                yield return Press(Key.Space);
        }

        /// <summary>
        /// Action "Point" gom mọi con trỏ: chuột thật của máy nhúc nhích là con trỏ game nhảy ra ngoài Game view (test R05 hỏng chập chờn).
        /// Giới hạn bản sao InputActionAsset của game chỉ nghe bàn phím và chuột giả của test.
        /// </summary>
        void ListenOnlyToTestDevices()
        {
            var field = typeof(SevenDays.Presentation.Input.InputSystemGameInput).GetField("actionsAsset", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field, "InputSystemGameInput.actionsAsset");
            var inputs = Object.FindObjectsByType<SevenDays.Presentation.Input.InputSystemGameInput>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(inputs, "Không thấy InputSystemGameInput");
            foreach (var input in inputs)
                ((InputActionAsset)field.GetValue(input)).devices = new InputDevice[] { keyboard, mouse };
        }

        void RedirectSave(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Persistent") return;
            var service = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SaveService>()).Single();
            var data = new SerializedObject(service);
            data.FindProperty("fileName").stringValue = save;
            data.FindProperty("continueOnStart").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        IEnumerator WaitForArea(string id)
        {
            float until = Time.realtimeSinceStartup + 30;
            while (areas.IsTransitioning || areas.Current.Value != id)
            {
                Assert.Less(Time.realtimeSinceStartup, until, "Loading " + id);
                yield return null;
            }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator StopGame()
        {
            SceneManager.sceneLoaded -= RedirectSave;
            SceneManager.SetActiveScene(original);
            foreach (string name in new[] { "Area_A01", "Area_BASE", "Persistent" })
            {
                var scene = SceneManager.GetSceneByName(name);
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            InputSystem.settings.editorInputBehaviorInPlayMode = oldInput;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            foreach (string path in new[] { save, save + ".bak", save + ".tmp" })
                if (File.Exists(path)) File.Delete(path);
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        IEnumerator FaceAndUse(IInteractable target)
        {
            Vector3 feet = target.FocusPoint - Vector3.forward * 0.85f;
            feet.y = 0.12f;
            Object.FindFirstObjectByType<PlayerController>().Teleport(feet, Quaternion.identity);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.AreSame(target, Object.FindFirstObjectByType<InteractionSensor>().Current, target.Prompt);
            yield return Press(Key.E);
        }

        [UnityTest]
        public IEnumerator RepairManualAndRemoveOldCore()
        {
            var bay = Object.FindObjectsByType<RepairBay>(FindObjectsSortMode.None).Single(b => b.ModuleId == "M02");
            yield return FaceAndUse(bay);
            var ui = Services.Get<RepairUiState>();
            Assert.IsTrue(ui.Visible);
            Assert.AreEqual(GameState.Repair, Services.Get<GameStateStack>().Current);
            yield return Press(Key.M);
            Assert.IsTrue(ui.ManualVisible);
            StringAssert.Contains("lõi", ui.ManualText.ToLower());
            Assert.AreEqual(GameState.Reading, Services.Get<GameStateStack>().Current);
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.ManualVisible);
            // Let the transition to the bench finish before projecting the parts onto the screen.
            yield return new WaitForSecondsRealtime(1f);
            var machine = Services.Get<MachineState>();
            for (int i = 1; i <= 3; i++)
            {
                var latch = GameObject.Find("Latch_" + i).transform;
                yield return Point(latch, false);
                var aimed = bay.Pick();
                yield return Point(latch, true);
                yield return Point(latch, false);
                var ray = Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(latch.position));
                var hits = string.Join(", ", Physics.RaycastAll(ray, 50f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance).Select(h => h.collider.name + "@" + h.distance.ToString("0.00") + "/" + LayerMask.LayerToName(h.collider.gameObject.layer)));
                Assert.AreEqual(i, machine.CurrentStep("R05"), $"Latch_{i}: Pick = {(aimed != null ? aimed.name : "null")}; con trỏ game {bay.Input?.Pointer} / chuột test {Camera.main.WorldToScreenPoint(latch.position)} / Mouse.current={(Mouse.current == mouse)} ctx={bay.Input?.Context}; tia trúng: {hits}");
            }
            yield return Point(GameObject.Find("OldCore").transform, true);
            var bin = GameObject.Find("CoreBin").transform;
            yield return Point(bin, true);
            yield return Point(bin, false);
            Assert.IsTrue(machine.IsCompleted("R05"));
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.Visible);
        }

        IEnumerator Point(Transform part, bool held)
        {
            var pos = Camera.main.WorldToScreenPoint(part.position);
            Assert.Greater(pos.z, 0f, part.name);
            Assert.That(pos.x, Is.InRange(0f, (float)Screen.width), part.name);
            Assert.That(pos.y, Is.InRange(0f, (float)Screen.height), part.name);
            var state = new MouseState { position = new Vector2(pos.x, pos.y) };
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, held));
            yield return null;
        }

        /// <summary>Việc mới chèn sau việc cũ, và hai đồ vật của Felix có bảng tên.</summary>
        [UnityTest]
        public IEnumerator NewGoals_GoAfterOldOnes_AndFelixBoxesHaveNames()
        {
            var world = Services.Get<WorldState>();
            foreach (var m in InspectRules.Modules) world.Set(InspectRules.Seen(m));
            world.Set(new FlagId("R05Completed"));
            yield return new WaitForSecondsRealtime(0.5f);
            var before = GoalLog.Numbered(world, DailyGoals.Open(world, Services.Get<KnowledgeState>(), Services.Get<Inventory>()));
            yield return new WaitForSecondsRealtime(8.2f);
            Assert.IsTrue(areas.GoTo(new AreaId("A01"))); yield return WaitForArea("A01");
            var box = Object.FindObjectsByType<SevenDays.Presentation.Story.FelixQuestInteractable>(FindObjectsSortMode.None).Single(f => !f.IsSampleTable);
            Object.FindFirstObjectByType<PlayerController>().Teleport(box.FocusPoint + new Vector3(-3f, 0f, -4.5f) + Vector3.down * 0.33f, Quaternion.identity);
            yield return new WaitForSecondsRealtime(1f);
            var names = Services.Get<WorldLabelState>().Entries.Select(e => e.Text).ToArray();
            CollectionAssert.Contains(names, "Hộp điều khiển"); CollectionAssert.Contains(names, "Bàn mẫu kim loại");
            world.Set(VillageFlags.Q02Done);
            yield return new WaitForSecondsRealtime(0.5f);
            var after = GoalLog.Numbered(world, DailyGoals.Open(world, Services.Get<KnowledgeState>(), Services.Get<Inventory>()));
            StringAssert.Contains("công tắc", after.Last().Text); Assert.Greater(after.Last().Number, before.Last().Number);
            var toast = Services.Get<ToastState>(); toast.Text = "Felix: Chạy rồi! Đây, hai công tắc và hợp chất liên kết."; toast.Until = Time.unscaledTime + 3f;
            yield return null;
        }

        /// <summary>Nút bánh răng: đang đi lại thì chuột khóa; bấm C thì chuột hiện ra và bấm được nút, bấm lại thì khóa.</summary>
        [UnityTest]
        public IEnumerator SettingsButton_KeyFreesTheMouse_AndClickOpensMenu()
        {
            yield return new WaitForSecondsRealtime(1f);
            var pause = Services.Get<PauseMenuState>();
            Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState);
            for (int i = 0; i < 5; i++)   // lần nào bấm cũng phải ăn
            {
                yield return Press(Key.C); yield return null;
                Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "Lần " + i); Assert.IsTrue(Cursor.visible);
                if (i == 4) break;
                yield return Press(Key.C); yield return null;
                Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState, "Lần " + i);
            }
            var at = new Vector2(Screen.width * 0.03f, Screen.height * 0.95f);
            Assert.AreEqual(0, pause.Gear.At(at), "Nút nằm ở góc trên bên trái");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, true));
            yield return null; yield return null;
            Assert.IsTrue(pause.Visible); Assert.AreEqual(GameState.Paused, Services.Get<GameStateStack>().Current);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(1f, 1f) });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null; yield return null;
            Assert.IsTrue(Cursor.visible, "Trong menu chuột luôn hiện");
            yield return Press(Key.Escape);
            Assert.IsFalse(pause.Visible);
        }

        /// <summary>Q01: Felix cho mang tấm sáng bóng về, nó nứt ở bàn gia công, quay lại đổi tấm đúng rồi làm được bánh răng.</summary>
        [UnityTest]
        public IEnumerator WrongAlloy_CracksAtTheBench_ThenSwapWorks()
        {
            var world = Services.Get<WorldState>(); var inventory = Services.Get<Inventory>(); var toast = Services.Get<ToastState>();
            var craft = Services.Get<CraftMenuState>(); var time = Services.Get<TimeManager>(); var alloy = new ItemId("MAT01"); var gear = new ItemId("CRA02");
            yield return UseTable();
            StringAssert.Contains("sáng bóng nhất", craft.Body);
            yield return Press(Key.Digit1);
            StringAssert.Contains("96", craft.Body);
            yield return Press(Key.Digit1);
            Assert.IsFalse(craft.Visible);
            Assert.AreEqual(0, AlloyTrial.Carried(world));
            StringAssert.Contains("tôi bảo mà", toast.Text);
            var menu = Services.Get<BagWatchState>();
            yield return Press(Key.Tab);
            Assert.AreEqual(1, menu.Rows.Count(r => r.Document == null && r.Stack.Item.Value == "MAT01"), "Tấm mang về hiện trong túi");
            yield return Press(Key.Escape);

            yield return UseBench();
            float clock = time.ActiveSeconds;
            yield return Press(Key.Digit1);
            Assert.IsFalse(craft.Visible);
            StringAssert.Contains("nứt đôi", toast.Text); StringAssert.EndsWith("Cứng thế mà giòn quá…", toast.Text);
            Assert.AreEqual(0, inventory.TotalCount(gear)); Assert.IsTrue(AlloyTrial.NeedsSwap(world));
            Assert.GreaterOrEqual(time.ActiveSeconds - clock, CraftRules.StandardSeconds - 1f, "Làm hỏng vẫn tốn thời gian");
            Assert.AreEqual(GameState.Playing, Services.Get<GameStateStack>().Current);

            yield return UseTable();
            StringAssert.Contains("giòn thế này", craft.Body); StringAssert.Contains("đã hỏng", craft.Body);
            yield return Press(Key.Digit1);
            Assert.IsTrue(craft.Visible, "Tấm hỏng không lấy lại được");
            yield return Press(Key.Digit2);
            yield return Press(Key.Digit2);
            Assert.IsTrue(world.IsSet(VillageFlags.Q01Done)); Assert.AreEqual(1, inventory.Count(alloy));
            yield return UseBench();
            yield return Press(Key.Digit1);
            Assert.AreEqual(1, inventory.TotalCount(gear)); Assert.AreEqual(0, inventory.Count(alloy));
        }

        IEnumerator UseTable()
        {
            if (areas.Current.Value != "A01") { Assert.IsTrue(areas.GoTo(new AreaId("A01"))); yield return WaitForArea("A01"); }
            yield return FaceAndUse(Object.FindObjectsByType<SevenDays.Presentation.Story.FelixQuestInteractable>(FindObjectsSortMode.None).Single(f => f.IsSampleTable));
        }

        IEnumerator UseBench()
        {
            if (areas.Current.Value != "BASE") { Assert.IsTrue(areas.GoTo(new AreaId("BASE"))); yield return WaitForArea("BASE"); }
            yield return FaceAndUse(Object.FindFirstObjectByType<CraftBenchInteractable>());
        }

        [UnityTest]
        public IEnumerator PickupBagWatchAndBook()
        {
            Assert.IsTrue(areas.GoTo(new AreaId("A01")));
            yield return WaitForArea("A01");
            // Bãi phế liệu (GDD v3.4 §3.3): lần E đầu quét, lần hai mới lấy; mẫu 2 độ cứng 78.
            var pickup = Object.FindObjectsByType<PickupPoint>(FindObjectsSortMode.None).First(p => p.PointId == ScrapYard.Group(1));
            var inventory = Services.Get<Inventory>();
            var alloy = new ItemId("MAT01");
            int before = inventory.Count(alloy);
            yield return FaceAndUse(pickup);
            Assert.AreEqual(before, inventory.Count(alloy), "Lần đầu chỉ quét");
            yield return Press(Key.E);
            Assert.AreEqual(before + 1, inventory.Count(alloy));
            Assert.IsTrue(pickup.IsPicked);
            var menu = Services.Get<BagWatchState>();
            yield return Press(Key.Tab);
            Assert.AreEqual(BagWatchMode.Bag, menu.Mode);
            yield return Press(Key.Q);
            Assert.AreEqual(BagWatchMode.Watch, menu.Mode);
            yield return Press(Key.Escape);
            Assert.AreEqual(BagWatchMode.None, menu.Mode);
            var book = Object.FindObjectsByType<BookInteractable>(FindObjectsSortMode.None).Single(b => b.Prompt.Contains("cơ khí"));
            yield return FaceAndUse(book);
            var ui = Services.Get<BookReadState>();
            Assert.IsTrue(ui.Visible);
            yield return Press(Key.Digit1);
            Assert.IsNotEmpty(ui.Feedback);
            yield return Press(Key.Digit2);
            Assert.IsFalse(ui.Visible);
            var page = Services.Get<DocumentState>();
            Assert.IsTrue(page.Visible, "Trả lời đúng thì sách mở ra ngay");
            var know = Services.Get<KnowledgeState>();
            Assert.IsTrue(know.HasBook(new BookId("BOOK01")));
            Assert.IsFalse(know.HasClue(new ClueId("L01")));
            while (page.Page < page.PageCount) { int at = page.Page; yield return Press(Key.D); Assert.AreEqual(at + 1, page.Page); }
            Assert.IsTrue(know.HasClue(new ClueId("L01")), "Lật tới phụ lục thì ghi manh mối");
            yield return Press(Key.Escape);
            Assert.IsFalse(page.Visible);
            Assert.AreEqual(GameState.Playing, Services.Get<GameStateStack>().Current);
            // Đọc xong thì mở lại được từ túi đồ.
            yield return Press(Key.Tab);
            menu.Selected = menu.Rows.FindIndex(r => r.Document != null && r.Document.Id == "BOOK01");
            Assert.GreaterOrEqual(menu.Selected, 0);
            yield return Press(Key.E);
            Assert.IsTrue(page.Visible);
            yield return Press(Key.Escape);
            yield return Press(Key.Escape);
            Assert.AreEqual(GameState.Playing, Services.Get<GameStateStack>().Current);
        }
    }
}
#endif
