#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Dialogue;
using SevenDays.Presentation.Repair;
using SevenDays.Presentation.Story;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SevenDays.Tests.PlayMode
{
    /// <summary>
    /// Chạy thử bốn kết thúc trên scene thật theo danh sách GDD v3.4 §10.4: cổng, hội thoại, cần khởi động và các trang kết thúc
    /// đều đi qua phím. Riêng 12 việc sửa được hoàn tất thẳng (đã có test riêng cho từng câu đố).
    /// </summary>
    public class EndingRunTests
    {
        Keyboard keyboard;
        Mouse mouse;
        Scene original;
        string save;
        int oldKnowledge;
        bool hadKnowledge;
        AreaManager areas;
        InputSettings.EditorInputBehaviorInPlayMode oldInput;

        ServiceRegistry Services => GameContext.Services;
        WorldState World => Services.Get<WorldState>();
        MachineState Machine => Services.Get<MachineState>();
        WatchTracker Watch => Services.Get<WatchTracker>();
        TimeManager Time => Services.Get<TimeManager>();
        StoryScreenState Screen => Services.Get<StoryScreenState>();
        GameStateStack State => Services.Get<GameStateStack>();

        [UnitySetUp]
        public IEnumerator StartGame()
        {
            hadKnowledge = PlayerPrefs.HasKey(KnowledgeProgress.PrefsKey);
            oldKnowledge = PlayerPrefs.GetInt(KnowledgeProgress.PrefsKey, 0);
            PlayerPrefs.SetInt(KnowledgeProgress.PrefsKey, 0);

            original = SceneManager.GetActiveScene();
            save = Path.Combine(Application.temporaryCachePath, "ending-" + Guid.NewGuid() + ".json");
            SceneManager.sceneLoaded += RedirectSave;
            oldInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return SceneManager.LoadSceneAsync("Persistent", LoadSceneMode.Additive);
            areas = Object.FindFirstObjectByType<AreaManager>();
            yield return WaitForArea("BASE");
            yield return null;
            yield return null;   // menu chính mở ở khung hình đầu
            if (Services.TryGet(out MainMenu menu)) menu.StartNew();
            Services.Get<StoryDirector>().SkipPrologue();
            yield return null; yield return null;
            if (State.Current == GameState.Cutscene) yield return Press(Key.Space);
            if (Time.Phase == DayPhase.DayOpening) Time.ConfirmDayOpening();
            yield return null;
            Assert.AreEqual(GameState.Playing, State.Current, "Chưa vào được trạng thái chơi");
        }

        void RedirectSave(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Persistent") return;
            var service = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SevenDays.Presentation.SaveSystem.SaveService>()).Single();
            var data = new SerializedObject(service);
            data.FindProperty("fileName").stringValue = save;
            data.FindProperty("continueOnStart").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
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
            if (hadKnowledge) PlayerPrefs.SetInt(KnowledgeProgress.PrefsKey, oldKnowledge); else PlayerPrefs.DeleteKey(KnowledgeProgress.PrefsKey);
            PlayerPrefs.Save();
        }

        // ---------- công cụ ----------

        IEnumerator WaitForArea(string id)
        {
            float until = UnityEngine.Time.realtimeSinceStartup + 30;
            while (areas.IsTransitioning || areas.Current.Value != id)
            {
                Assert.Less(UnityEngine.Time.realtimeSinceStartup, until, "Đang nạp " + id);
                yield return null;
            }
            yield return null;
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        static Key Digit(int index) => Key.Digit1 + index;

        void Finish(params string[] ids) { foreach (var id in ids) Machine.ForceComplete(id); }

        /// <summary>Xong mọi việc sửa trừ những việc được nêu.</summary>
        void FinishAllExcept(params string[] keep)
        {
            foreach (var t in Machine.Tasks.ToList())
                if (!keep.Contains(t.id)) Machine.ForceComplete(t.id);
        }

        /// <summary>Lần 1 (§9.1): dầu đổ lên đồng hồ trong R04, xong R04 thì Nolan cầm đi.</summary>
        void FirstLoss()
        {
            Finish("R05", "R02", "R01");
            Assert.IsTrue(Watch.Spill(), "Dầu phải đổ lên đồng hồ");
            Assert.AreEqual(WatchLocation.OnTable, Watch.Location);
            Finish("R04");
            Assert.AreEqual(WatchLocation.NolanHas, Watch.Location, "Xong R04 thì Nolan cầm đồng hồ");
        }

        /// <summary>Mở cổng ở khu hiện tại và chọn đích thứ nhất bằng phím.</summary>
        IEnumerator UsePortalToFirst()
        {
            var portal = Object.FindObjectsByType<SevenDays.Presentation.Interaction.PortalInteractable>(FindObjectsSortMode.None)
                .Single(p => p.gameObject.scene.name == "Area_" + areas.Current.Value);
            Assert.IsTrue(portal.CanInteract(out var why), "Cổng: " + why);
            portal.Interact();
            yield return null;
            Assert.IsTrue(Services.Get<PortalMenuState>().Visible, "Menu cổng phải mở");
            yield return Press(Key.Digit1);
        }

        IEnumerator Travel(string to)
        {
            yield return UsePortalToFirst();
            yield return WaitForArea(to);
            Assert.AreEqual(GameState.Playing, State.Current, "Dịch chuyển xong phải chơi tiếp được");
        }

        NpcDialogueInteractable Npc(string name) =>
            Object.FindObjectsByType<NpcDialogueInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(n => n.Prompt.EndsWith(name));

        IEnumerator Choose(string text)
        {
            var ui = Services.Get<DialogueState>();
            int i = ui.Choices.FindIndex(c => c.Contains(text));
            Assert.GreaterOrEqual(i, 0, $"Không thấy lựa chọn \"{text}\" trong: {string.Join(" | ", ui.Choices)}");
            yield return Press(Digit(i));
        }

        /// <summary>Lật trang bằng E tới khi điều kiện đúng.</summary>
        IEnumerator PageUntil(Func<bool> done, string what, Action eachPage = null)
        {
            for (int i = 0; i < 40 && !done(); i++)
            {
                eachPage?.Invoke();
                yield return Press(Key.E);
            }
            Assert.IsTrue(done(), what + $" (đang hiện: {Screen.Heading} / {Screen.Body})");
        }

        bool OnCard => Screen.Visible && Screen.Space && Screen.Heading.Contains("Tri thức");

        /// <summary>Đi hết kết thúc, kiểm thẻ tri thức mở đúng một thẻ và còn lưu trong PlayerPrefs.</summary>
        IEnumerator ExpectEnding(EndingId id, string cardTitle, Action eachPage = null)
        {
            Assert.AreEqual(GameState.Ended, State.Current, "Phải vào kết thúc " + EndingRules.Code(id));
            var written = new SevenDays.Save.SaveFileStore(save).Read();
            Assert.IsNotNull(written, "Kết thúc phải được ghi trước khi phát cảnh");
            Assert.AreEqual((int)id, written.Ending, "Bản lưu phải ghi đúng kết thúc (BUG-12)");
            Assert.IsTrue(Services.Get<SevenDays.Presentation.SaveSystem.SaveService>().HasEndedSave);
            yield return PageUntil(() => OnCard, "Phải tới thẻ tri thức của " + EndingRules.Code(id), eachPage);
            StringAssert.Contains("+1 Tri thức", Screen.Heading);
            StringAssert.Contains(cardTitle, Screen.Heading);
            StringAssert.Contains("Tri thức 1/4", Screen.Footer);
            var saved = new KnowledgeProgress(PlayerPrefs.GetInt(KnowledgeProgress.PrefsKey, 0));
            Assert.AreEqual(1, saved.Count, "Mỗi kết thúc mở đúng một thẻ");
            Assert.IsTrue(saved.Has(id), "Thẻ của " + EndingRules.Code(id) + " phải được lưu");
        }

        LaunchLeverInteractable Lever => Object.FindFirstObjectByType<LaunchLeverInteractable>();

        IEnumerator PullLever()
        {
            Assert.IsTrue(Lever.CanInteract(out var why), "Cần khởi động: " + why);
            Lever.Interact();
            yield return null;
        }

        IEnumerator FinishConfrontation(bool truthKnown)
        {
            yield return null; yield return null;
            Assert.IsTrue(Screen.Visible, "Đối chất phải hiện");
            Assert.AreEqual(GameState.Dialogue, State.Current);
            yield return PageUntil(() => Watch.TrapDone, "Đối chất phải kết thúc");
            Assert.AreEqual(WatchLocation.OnWrist, Watch.Location, "Sau đối chất Casper đeo lại đồng hồ");
            Assert.AreEqual(GameState.Playing, State.Current);
            Assert.AreEqual(truthKnown, World.IsSet(StoryFlags.TruthKnown));
        }

        /// <summary>Lần 2 (§9.2): đồng hồ trong khe, lần chạy thử đầu đã xong và Nolan bảo đi gọi người.</summary>
        void SecondLossBaited()
        {
            Assert.IsTrue(Watch.InsertIntoSlot(), "Cắm đồng hồ vào khe");
            Assert.IsTrue(Watch.SlotReady);
            World.Set(StoryFlags.SlotBaited);
        }

        void AdvanceToDay(int day)
        {
            while (Time.Day < day)
            {
                while (Time.Phase != DayPhase.DayEnd) Time.Tick(30f, true);
                Time.AcknowledgeDayEnd();
                Time.ConfirmDayOpening();
            }
        }

        // ---------- §10.4 ----------

        [UnityTest]
        public IEnumerator SE_FirstLoss_LeaveBeforeR07IsSafe_LeaveAfterR07IsLeftBehind()
        {
            FirstLoss();
            yield return null;

            // "Rời căn cứ để đi tìm đá (trước R07) không kích hoạt SE."
            yield return Travel("A01");
            Assert.AreEqual(WatchLocation.NolanHas, Watch.Location);
            yield return Travel("BASE");

            FinishAllExcept("R08");
            Assert.IsTrue(Services.Get<StoryDirector>().WouldLeaveWatchBehind);
            yield return UsePortalToFirst();
            yield return null;
            Assert.AreEqual("BASE", areas.Current.Value, "Không được dịch chuyển: kết thúc chặn lại");

            bool flipped = false, missed = false;
            yield return ExpectEnding(EndingId.LeftBehind, "Einstein–Rosen Bridge", () =>
            {
                if (Screen.Flipping) { flipped = true; Assert.AreEqual(Time.Day, Screen.FlipFromNumber); Assert.AreEqual(Time.Day + 4, Screen.FlipToNumber); }
                if (Screen.Body.Contains("???")) missed = true;
            });
            Assert.IsTrue(flipped, "Phải có trang lật số ngày (ngày đang chơi + 4)");
            Assert.IsTrue(missed, "Sau SE phải hiện các dấu hiệu bỏ lỡ dạng \"???\"");
        }

        [UnityTest]
        public IEnumerator AskNolan_KeepThenChangeMind_GetsWatchBack_AndR08CanRun()
        {
            FirstLoss();
            yield return null;
            Assert.IsFalse(Watch.OnWrist, "HUD ẩn số ngày khi đồng hồ không ở trên tay");

            // Q: "Đồng hồ không ở trên tay." → mở câu hỏi với Nolan.
            yield return Press(Key.Q);
            Assert.IsTrue(World.IsSet(StoryFlags.WatchNoticed), "Bấm Q phải nhận ra đồng hồ đã mất");
            if (State.Current != GameState.Playing) yield return Press(Key.Q);
            if (State.Current != GameState.Playing) yield return Press(Key.Escape);
            Assert.AreEqual(GameState.Playing, State.Current);

            var nolan = Npc("Nolan");
            Assert.IsTrue(nolan.CanInteract(out var why), why);
            nolan.Interact();
            yield return null;
            yield return Choose("đồng hồ");
            yield return Choose("giữ giúp");
            Assert.AreEqual(WatchLocation.NolanHas, Watch.Location, "Chọn \"giữ giúp\" thì Nolan vẫn giữ");
            yield return Choose(DialogueRunner.OtherText);
            yield return Choose("đồng hồ");   // vẫn hỏi lại được
            yield return Choose("xin lại");
            yield return null;
            Assert.AreEqual(WatchLocation.OnWrist, Watch.Location, "Xin lại thì đồng hồ về tay");
            yield return Press(Key.Escape);
            Assert.AreEqual(GameState.Playing, State.Current);

            FinishAllExcept("R08");
            Assert.IsFalse(Services.Get<StoryDirector>().WouldLeaveWatchBehind, "Đồng hồ trên tay thì rời căn cứ an toàn");
            Assert.IsTrue(Watch.InsertIntoSlot(), "R08 chạy được: cắm đồng hồ vào khe");
            Assert.IsTrue(Watch.SlotReady);
        }

        [UnityTest]
        public IEnumerator SE_SecondLoss_LeaveWithWatchInSlot()
        {
            FinishAllExcept("R08");
            SecondLossBaited();
            yield return UsePortalToFirst();
            yield return null;
            yield return ExpectEnding(EndingId.LeftBehind, "Einstein–Rosen Bridge");
        }

        [UnityTest]
        public IEnumerator SecondLoss_PullWatch_Confronts_Unaware_NoTogetherChoice()
        {
            FinishAllExcept("R08");
            SecondLossBaited();
            // Rút đồng hồ khỏi khe (LocatorSlot.Tick): đeo lại rồi rời khoang để đối chất.
            Watch.ReturnToWrist();
            Object.FindObjectsByType<RepairBay>(FindObjectsSortMode.None).First().LeaveForConfrontation();
            yield return FinishConfrontation(truthKnown: false);

            // Chỉ thiếu R08: đánh cược. Chưa biết sự thật thì không có "Cùng về".
            yield return PullLever();
            Assert.AreEqual(GameState.Dialogue, State.Current);
            Assert.AreEqual(1, Screen.Choices.Count, "Chưa biết sự thật: chỉ có \"Đi một mình\" — " + string.Join(" | ", Screen.Choices));
            StringAssert.Contains("một lần", Screen.Heading);
            yield return Press(Key.Escape);
            Assert.AreEqual(GameState.Playing, State.Current);
        }

        [UnityTest]
        public IEnumerator NE_StayAndFinishR08_LeverConfronts_ThenGoAlone()
        {
            FinishAllExcept("R08");
            SecondLossBaited();
            Finish("R08");
            yield return PullLever();   // Nolan đứng chắn trước cần gạt
            yield return FinishConfrontation(truthKnown: false);

            yield return PullLever();
            StringAssert.Contains("T = 100", Screen.Heading);
            Assert.AreEqual(1, Screen.Choices.Count);
            yield return Press(Key.Digit1);
            yield return ExpectEnding(EndingId.AloneHome, "Many-Worlds Interpretation");
        }

        [UnityTest]
        public IEnumerator GE_ShedPage_Rowan_Confront_R08_TakeNolan()
        {
            Finish("R05");
            AdvanceToDay(2);
            World.Set(StoryFlags.Page1);   // đọc trang nhật ký rách trong kho (DocumentReader có test riêng)
            Assert.IsTrue(World.IsSet(StoryFlags.HasEvidence), "Có bằng chứng từ ngày 2");

            yield return Travel("A01");
            var rowan = Npc("Rowan");
            Assert.IsTrue(rowan.gameObject.activeInHierarchy, "Rowan phải có mặt ban ngày");
            rowan.Interact();
            yield return null;
            yield return Choose("Anh biết gì");
            Assert.IsTrue(World.IsSet(StoryFlags.TruthKnown), "Rowan kể sự thật");
            Assert.IsTrue(World.IsSet(StoryFlags.Page2));
            yield return Press(Key.Escape);
            yield return Travel("BASE");

            FinishAllExcept("R08");
            SecondLossBaited();
            Finish("R08");
            yield return PullLever();
            yield return FinishConfrontation(truthKnown: true);

            yield return PullLever();
            Assert.AreEqual(2, Screen.Choices.Count, "Biết sự thật: có \"Lên đi, Nolan\"");
            StringAssert.Contains("Lên đi, Nolan", Screen.Choices[1]);
            yield return Press(Key.Digit2);
            yield return ExpectEnding(EndingId.TogetherHome, "Brane Cosmology");
        }

        [UnityTest]
        public IEnumerator BE_NightThreeRunsOut_SignalFallsBy43_29_14()
        {
            Finish("R05");
            int[] expected = { 43, 29, 14 };
            for (int day = 1; day <= TimeManager.TotalDays; day++)
            {
                AdvanceToDay(day);
                Assert.AreEqual(expected[day - 1], SignalRules.SignalPercent(Time), $"Tín hiệu sáng ngày {day}");
            }
            while (!Time.IsEnded) Time.Tick(30f, true);
            yield return null; yield return null;
            yield return ExpectEnding(EndingId.Stranded, "Traversable Wormhole");
        }

        [UnityTest]
        public IEnumerator Continue_KeepsWatchInAllFourPlaces()
        {
            var save = Services.Get<SevenDays.Presentation.SaveSystem.SaveService>();
            Finish("R05", "R02", "R01");

            void Put(WatchLocation where)
            {
                Watch.ReturnToWrist();
                foreach (var f in new[] { StoryFlags.WatchSpilled, StoryFlags.TrapDone }) World.Clear(f);
                switch (where)
                {
                    case WatchLocation.OnTable: Watch.Spill(); break;
                    case WatchLocation.NolanHas: Watch.Spill(); Watch.TakeByNolan(); break;
                    case WatchLocation.InSlot: Watch.InsertIntoSlot(); break;
                }
                Assert.AreEqual(where, Watch.Location);
            }

            foreach (WatchLocation where in Enum.GetValues(typeof(WatchLocation)))
            {
                Put(where);
                Assert.IsTrue(save.Save(), "Lưu");
                Put(where == WatchLocation.OnWrist ? WatchLocation.InSlot : WatchLocation.OnWrist);
                Assert.IsTrue(save.Load(), "Tiếp tục");
                yield return WaitForArea("BASE");
                yield return null;
                Assert.AreEqual(where, Watch.Location, "Sau Continue đồng hồ phải ở " + where);
            }
        }
    }
}
#endif
