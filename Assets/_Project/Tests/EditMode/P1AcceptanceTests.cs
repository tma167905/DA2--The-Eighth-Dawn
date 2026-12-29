using System.IO;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Save;
using UnityEditor;
using UnityEngine;

namespace SevenDays.Tests.EditMode
{
    /// <summary>
    /// S6.7–S6.8: nghiệm thu P1 ở mức "walkthrough không đầu" — ghép các dịch vụ Core như GameRoot (không cần Scene/Play) và đi hết
    /// luồng: nhặt → đọc BOOK01 → Rowan/Q04 → R05 → R03 → lưu → Continue. Các TC liên quan: xem Docs/16_P1_Walkthrough.md.
    /// </summary>
    public class P1AcceptanceTests
    {
        string _dir;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "sd_p1_" + System.Guid.NewGuid().ToString("N")); }
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        sealed class Rig
        {
            public EventBus Bus = new EventBus();
            public WorldState World = new WorldState();
            public Inventory Inv = new Inventory();
            public KnowledgeState Know;
            public MachineState Machine;
            public TimeManager Time = new TimeManager();
            public PlacementSeed Seed = new PlacementSeed(1234);
            public Rig()
            {
                World.Changed += (f, v) => Bus.Publish(new FlagChanged(f, v));
                Know = new KnowledgeState(World);
                Machine = new MachineState(World, Catalog().Tasks);
                new QuestBinder(Bus, World);
                new GateBinder(Bus, World);
            }
            public SaveData Capture() => SaveMapper.Capture(Time, World, Seed, Inv, "BASE", Vector3.zero, 0f, Machine);
        }

        static RepairCatalog Catalog() => AssetDatabase.LoadAssetAtPath<RepairCatalog>("Assets/_Project/Data/Repair/RepairCatalog.asset");
        static DialogueDefinition Rowan() => AssetDatabase.LoadAssetAtPath<DialogueDefinition>("Assets/_Project/Data/Dialogue/Dialogue_NPC01_Rowan.asset");

        // ---------- luồng P1 ----------

        [Test]
        public void Walkthrough_Rowan_Book01_R05_R03_Save_Continue()
        {
            var a = new Rig();
            a.Time.ConfirmDayOpening();

            // Rowan: chủ đề sách → CL02 + Q04 nhận
            var talk = new DialogueRunner(a.World, a.Know);
            Assert.IsTrue(talk.Begin(Rowan()));
            for (int i = 0; i < talk.ChoiceTexts.Count; i++) if (talk.ChoiceTexts[i] == "Tôi tìm sách về cơ khí.") { talk.Choose(i); break; }
            Assert.IsTrue(a.Know.HasClue(new ClueId("CL02")));
            Assert.AreEqual(QuestStatus.InProgress, QuestRules.StatusOf(a.World, "Q04"));

            // Đọc BOOK01 → Q04 xong
            a.Know.UnlockBook(new BookId("BOOK01"));
            a.Bus.Publish(new BookRead(new BookId("BOOK01")));
            Assert.AreEqual(QuestStatus.Completed, QuestRules.StatusOf(a.World, "Q04"));

            // R05 (không vật tư) → cờ R05Completed
            Assert.IsTrue(a.Machine.Begin("R05"));
            Assert.IsTrue(a.Machine.TryComplete("R05", a.Inv, a.Know, out _));
            Assert.IsTrue(a.World.IsSet(new FlagId("R05Completed")));

            // R03: thiếu CRA02 → từ chối, không đổi gì; có → trừ đúng 1
            a.Machine.Begin("R03");
            Assert.IsFalse(a.Machine.TryComplete("R03", a.Inv, a.Know, out var miss));
            Assert.AreEqual(1, miss.Count);
            a.Inv.Add(new ItemId("CRA02"), 1);
            Assert.IsTrue(a.Machine.TryComplete("R03", a.Inv, a.Know, out _));
            Assert.AreEqual(0, a.Inv.Count(new ItemId("CRA02")));
            Assert.AreEqual(55f, a.Machine.ProgressPercent(), 0.001f);   // sẵn 45 + R05 6,25 + R03 3,75

            // Lưu → đọc từ đĩa → nạp vào phiên mới
            var store = new SaveFileStore(Path.Combine(_dir, "s.json"));
            Assert.IsTrue(store.Write(a.Capture()));
            var b = new Rig();
            SaveMapper.Apply(store.Read(), b.Time, b.World, b.Seed, b.Inv, b.Machine);
            Assert.AreEqual(55f, b.Machine.ProgressPercent(), 0.001f);
            Assert.IsTrue(b.Know.HasBook(new BookId("BOOK01")));
            Assert.IsTrue(b.Know.HasClue(new ClueId("CL02")));
            Assert.AreEqual(QuestStatus.Completed, QuestRules.StatusOf(b.World, "Q04"));
            Assert.IsTrue(b.World.IsSet(new FlagId("R03Completed")));

            // TC14: xong rồi tải lại → không trừ vật tư, không hoàn tất lần hai, không cộng T
            b.Inv.Add(new ItemId("CRA02"), 1);
            Assert.IsFalse(b.Machine.TryComplete("R03", b.Inv, b.Know, out _));
            Assert.AreEqual(1, b.Inv.Count(new ItemId("CRA02")));
            Assert.AreEqual(55f, b.Machine.ProgressPercent(), 0.001f);
        }

        // ---------- S6.7: bước dở ----------

        [Test]
        public void Continue_MidTask_KeepsCurrentStepAndPuzzleState_ThenClearsOnCompletion()
        {
            var a = new Rig();
            a.Machine.Begin("R05"); a.Machine.SetProgress("R05", 2);
            a.Machine.Begin("R03"); a.Machine.SetProgress("R03", 1, "135");
            var store = new SaveFileStore(Path.Combine(_dir, "s.json"));
            store.Write(a.Capture());

            var b = new Rig();
            SaveMapper.Apply(store.Read(), b.Time, b.World, b.Seed, b.Inv, b.Machine);
            Assert.AreEqual(2, b.Machine.CurrentStep("R05"));
            Assert.AreEqual("135", b.Machine.PuzzleState("R03"));
            Assert.AreEqual(RepairStatus.InProgress, b.Machine.Status("R05"));

            b.Machine.TryComplete("R05", b.Inv, b.Know, out _);
            Assert.AreEqual(0, b.Machine.CurrentStep("R05"), "Xong thì không còn bước dở");
            b.Machine.SetProgress("R05", 3);
            Assert.AreEqual(0, b.Machine.CurrentStep("R05"), "Việc đã xong bỏ qua ghi bước");
        }

        [Test]
        public void SaveV2File_WithoutStepFields_StillLoads()
        {
            var json = "{\"Version\":2,\"Day\":2,\"Phase\":1,\"PhaseRemaining\":100,\"AreaId\":\"A01\"}";
            Directory.CreateDirectory(_dir);
            var path = Path.Combine(_dir, "old.json");
            File.WriteAllText(path, json);
            var d = new SaveFileStore(path).Read();
            Assert.IsNotNull(d);
            var m = new MachineState(new WorldState(), Catalog().Tasks);
            Assert.DoesNotThrow(() => m.Restore(d.Repair));
        }

        // ---------- S6.7: cổng thật ----------

        [Test]
        public void Gates_DeriveFromRootFlags_AndPersistAcrossContinue()
        {
            var a = new Rig();
            Assert.IsFalse(a.World.IsSet(new FlagId("A03Unlocked")));
            a.Know.Learn(new ClueId("CL05"));
            Assert.IsFalse(a.World.IsSet(new FlagId("A03Unlocked")), "Còn thiếu Q08");
            a.World.Set(new FlagId("Q08Completed"));
            Assert.IsTrue(a.World.IsSet(new FlagId("A03Unlocked")));
            Assert.IsFalse(a.World.IsSet(new FlagId("A02DestinationUnlocked")));
            a.Know.Learn(new ClueId("CL03")); a.World.Set(new FlagId("A02RingsSolved"));
            Assert.IsTrue(a.World.IsSet(new FlagId("A02DestinationUnlocked")));

            var b = new Rig();
            SaveMapper.Apply(a.Capture(), b.Time, b.World, b.Seed, b.Inv, b.Machine);
            Assert.IsTrue(b.World.IsSet(new FlagId("A03Unlocked")));
            Assert.AreEqual(0, GateRules.Evaluate(b.World), "Idempotent");
        }

        // ---------- S6.7: tóm tắt Continue ----------

        [Test]
        public void ContinueSummary_HasThreeLines_NoAnswers()
        {
            var a = new Rig();
            a.Machine.ForceComplete("R05");
            a.Machine.SetProgress("R03", 1, "135");
            var d = a.Capture(); d.Day = 3; d.Phase = (int)DayPhase.Night; d.PhaseRemaining = 95f; d.AreaId = "A01";
            var s = ContinueSummary.Build(d, Catalog().Tasks);
            Assert.AreEqual(3, s.Length);
            StringAssert.Contains("Ngày 3 ", s[0]); StringAssert.DoesNotContain("/", s[0]); StringAssert.Contains("Tối", s[0]); StringAssert.Contains("1:35", s[0]);
            StringAssert.Contains("Khu định cư", s[1]); StringAssert.Contains("T = ", s[1]);
            StringAssert.StartsWith("Nhiệm vụ 1:", s[2]);   // đánh số theo lúc hiện ra
            foreach (var line in s) { StringAssert.DoesNotContain("135", line); StringAssert.DoesNotContain("góc", line); }
        }

        // ---------- S6.8: các TC/tiêu chí P1 còn lại ----------

        [Test]
        public void TC10_ManualAndReading_StopClock_RepairRuns()
        {
            Assert.IsTrue(GameStateRules.IsClockRunning(GameState.Repair));
            Assert.IsTrue(GameStateRules.IsClockRunning(GameState.Playing));
            Assert.IsFalse(GameStateRules.IsClockRunning(GameState.Reading));
            Assert.IsFalse(GameStateRules.IsClockRunning(GameState.Dialogue));
            var t = new TimeManager(); t.ConfirmDayOpening();
            t.Tick(50f, GameStateRules.IsClockRunning(GameState.Reading));
            Assert.AreEqual(0f, t.ActiveSeconds, 0.0001f);
        }

        [Test]
        public void SeededPlacement_StableForSeed_AndVariesAcrossSeeds()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int seed = 0; seed < 40; seed++)
            {
                int c1 = SeededPlacement.Choose(seed, "A01_MAT01", 3), c2 = SeededPlacement.Choose(seed, "A01_MAT01", 3);
                Assert.AreEqual(c1, c2);
                Assert.That(c1, Is.InRange(0, 2));
                seen.Add(c1);
            }
            Assert.AreEqual(3, seen.Count, "Mọi ứng viên đều có thể được chọn");
        }

        [Test]
        public void Inventory_ReservedUnits_AreNotConsumedTwice_ByRepair()
        {
            var a = new Rig();
            a.Inv.Add(new ItemId("CRA02"), 1);
            Assert.IsTrue(a.Inv.TryReserve(new[] { new ItemStack(new ItemId("CRA02"), 1) }));   // giữ chỗ cho mẻ (P2)
            a.Know.UnlockBook(new BookId("BOOK01"));
            a.Machine.Begin("R03");
            Assert.IsFalse(a.Machine.TryComplete("R03", a.Inv, a.Know, out _), "Vật phẩm đang giữ chỗ không dùng được");
            Assert.AreEqual(1, a.Inv.Count(new ItemId("CRA02")));
        }
    }
}
