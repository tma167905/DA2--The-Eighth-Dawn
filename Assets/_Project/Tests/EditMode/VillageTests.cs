using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Story;

namespace SevenDays.Tests.EditMode
{
    /// <summary>Luật thu thập ở A01, R19, R06, mở đầu và danh sách dấu hiệu bỏ lỡ (GDD v3.4 §3.3, §5.6, §5.8, §6, §9.5).</summary>
    public class VillageTests
    {
        sealed class Rig
        {
            public readonly WorldState World = new WorldState();
            public readonly EventBus Bus = new EventBus();
            public readonly Inventory Inv = new Inventory();
            public readonly GiftBinder Gifts;
            public Rig()
            {
                World.Changed += (f, v) => Bus.Publish(new FlagChanged(f, v));
                Inv.Changed += (id, d) => Bus.Publish(new InventoryChanged(id, d));
                Gifts = new GiftBinder(Bus, World, Inv);
            }
        }

        [Test]
        public void Q01_OnlyTheDullGreyPlatePasses_AndTheShinyOneIsHardestButBrittle()
        {
            int passing = 0, hardest = 0;
            for (int i = 0; i < AlloyTest.Samples.Length; i++)
            {
                if (AlloyTest.Samples[i].Passes) passing++;
                if (AlloyTest.Samples[i].Strength > AlloyTest.Samples[hardest].Strength) hardest = i;
            }
            Assert.AreEqual(1, passing);
            Assert.AreEqual(0, hardest, "Felix gợi ý tấm sáng bóng nhất, cứng nhất thật");
            Assert.IsTrue(AlloyTest.TooBrittle(AlloyTest.Samples[hardest].Strength), "Chọn số cao nhất phải sai, nên cần sổ tay");
            Assert.IsTrue(AlloyTest.Passes(70) && AlloyTest.Passes(90)); Assert.IsFalse(AlloyTest.Passes(69) || AlloyTest.Passes(91));
            CollectionAssert.AreEquivalent(new[] { 96, 78, 55 }, System.Array.ConvertAll(AlloyTest.Samples, s => s.Strength));
        }

        [Test]
        public void Q02_HasExactlyOneSetting()
        {
            int found = 0;
            for (int a = 0; a <= SwitchBox.Max; a++)
                for (int b = 0; b <= SwitchBox.Max; b++)
                    if (SwitchBox.Solved(a, b)) { found++; Assert.AreEqual((2, 3), (a, b)); }
            Assert.AreEqual(1, found);
        }

        [Test]
        public void Q01_WrongPlate_SpoilsAtBench_WithoutCostingGoodAlloy()
        {
            var r = new Rig(); var alloy = new ItemId("MAT01");
            var gear = CraftRules.All[0]; var plate = CraftRules.All[2];
            Assert.IsTrue(AlloyTrial.Take(r.World, 0));
            Assert.IsFalse(r.World.IsSet(VillageFlags.Q01Done)); Assert.AreEqual(0, r.Inv.Count(alloy), "Tấm sai không vào túi thật");
            Assert.AreEqual(1, CraftRules.Plates(r.Inv, r.World), "Người chơi vẫn thấy có một tấm");
            Assert.AreEqual(-1, CraftRules.TrySpoil(r.Inv, r.World, plate), "Chưa đủ hai tấm thì chưa làm");
            r.Inv.Add(alloy, 1);
            Assert.AreEqual(0, CraftRules.TrySpoil(r.Inv, r.World, gear));
            Assert.AreEqual(1, r.Inv.Count(alloy), "Hợp kim tốt còn nguyên");
            Assert.IsTrue(AlloyTrial.NeedsSwap(r.World)); Assert.IsFalse(AlloyTrial.Take(r.World, 0), "Tấm hỏng không lấy lại được");
            Assert.IsTrue(AlloyTrial.Take(r.World, 2)); Assert.AreEqual(2, CraftRules.TrySpoil(r.Inv, r.World, gear));
            Assert.IsTrue(AlloyTrial.Take(r.World, 1), "Hỏng cả hai tấm sai vẫn đổi được tấm đúng");
            Assert.AreEqual(2, r.Inv.Count(alloy)); Assert.IsFalse(AlloyTrial.NeedsSwap(r.World));
            Assert.AreEqual(-1, CraftRules.TrySpoil(r.Inv, r.World, gear)); Assert.IsTrue(CraftRules.TryCraft(r.Inv, r.World, gear));
        }

        [Test]
        public void Q01_SwappingBeforeCrafting_ReturnsTheWrongPlate()
        {
            var r = new Rig();
            AlloyTrial.Take(r.World, 0); AlloyTrial.Take(r.World, 2);
            Assert.AreEqual(2, AlloyTrial.Carried(r.World));
            AlloyTrial.Take(r.World, 1);
            Assert.IsFalse(AlloyTrial.IsCarrying(r.World)); Assert.AreEqual(1, r.Inv.Count(new ItemId("MAT01")));
        }

        [Test]
        public void Goals_SendPlayerToBench_ThenBackToFelix_AndNeverToAnEmptyScrapYard()
        {
            var r = new Rig(); var k = new KnowledgeState(r.World);
            System.Func<int, string> Target = n => { foreach (var g in DailyGoals.Open(r.World, k, r.Inv)) if (g.Number == n) return g.Target; return null; };
            Assert.AreEqual("sampletable", Target(5));
            AlloyTrial.Take(r.World, 0); Assert.AreEqual("bench", Target(6)); Assert.IsNull(Target(5));
            CraftRules.TrySpoil(r.Inv, r.World, CraftRules.All[0]); Assert.AreEqual("sampletable", Target(5)); Assert.IsNull(Target(6));
            // Bỏ qua Felix, làm bánh răng bằng phế liệu: tấm còn thiếu phải chỉ về bàn mẫu khi bãi đã hết.
            for (int i = 0; i < ScrapYard.Strengths.Length; i++)
                if (AlloyTest.Passes(ScrapYard.Strengths[i])) { r.World.Set(new FlagId("Picked_" + ScrapYard.Group(i))); r.Inv.Add(new ItemId("MAT01"), 1); }
            Assert.IsTrue(CraftRules.TryCraft(r.Inv, r.World, CraftRules.All[0]));
            r.World.Set(new FlagId("R03Completed")); Assert.AreEqual("sampletable", Target(8));
            AlloyTrial.Take(r.World, 1); Assert.AreEqual("bench", Target(8));
        }

        [Test]
        public void ScrapYard_FivePoints_TwoPass()
        {
            Assert.AreEqual(5, ScrapYard.Strengths.Length);
            int pass = 0;
            foreach (var s in ScrapYard.Strengths) if (AlloyTest.Passes(s)) pass++;
            Assert.AreEqual(2, pass);
        }

        [Test]
        public void Quests_GiveFelixItemsOnce_EvenIfFlagSetAgain()
        {
            var r = new Rig();
            r.World.Set(VillageFlags.Q01Done);
            r.World.Set(VillageFlags.Q02Done);
            r.World.Set(VillageFlags.Q02Done);
            Assert.AreEqual(1, r.Inv.Count(new ItemId("MAT01")));
            Assert.AreEqual(2, r.Inv.Count(new ItemId("COM03")));
            Assert.AreEqual(1, r.Inv.Count(new ItemId("CON01")));
        }

        [Test]
        public void NolanFetchesChip_GivesChipAndBook02_AndEmptiesTheShed()
        {
            var r = new Rig();
            r.World.Set(VillageFlags.NolanFetchedChip);
            Assert.AreEqual(1, r.Inv.Count(new ItemId("COM04")));
            Assert.IsTrue(r.World.IsSet(new FlagId("Book_BOOK02")));
            Assert.IsTrue(r.World.IsSet(VillageFlags.ShedChipPicked), "Chip trong kho coi như đã lấy");
        }

        [Test]
        public void NolanFetch_AfterPlayerTookChip_GivesNoSecondChip()
        {
            var r = new Rig();
            r.World.Set(VillageFlags.ShedChipPicked);
            r.Inv.Add(new ItemId("COM04"), 1);
            r.World.Set(VillageFlags.NolanFetchedChip);
            Assert.AreEqual(1, r.Inv.Count(new ItemId("COM04")));
        }

        [Test]
        public void R19_FiveRules_ReportFirstBroken_AndShortedE()
        {
            const int A = 1, B = 2, C = 4, D = 8, E = 16, F = 32;
            Assert.AreEqual(0, ControlRules.FirstBrokenRule(A | B | D | F));
            Assert.AreEqual(0, ControlRules.FirstBrokenRule(A | C | E | F), "Nghiệm thứ hai thỏa luật trong sách");
            Assert.IsFalse(ControlRules.LogicSatisfied(A | C | E | F), "…nhưng E chập nên không giữ được");
            Assert.AreEqual(1, ControlRules.FirstBrokenRule(B | D | F));
            Assert.AreEqual(2, ControlRules.FirstBrokenRule(A | B | C | D | F));
            Assert.AreEqual(3, ControlRules.FirstBrokenRule(A | B | F));
            Assert.AreEqual(4, ControlRules.FirstBrokenRule(A | B | D));
            Assert.AreEqual(5, ControlRules.FirstBrokenRule(A | C | F));
            Assert.AreEqual(0, ControlRules.Toggle(A | B, 4), "Bật E: cả sáu công tắc tự gạt xuống");
            Assert.AreEqual(A, ControlRules.Toggle(A | B, 1));
        }

        [Test]
        public void R06_FourStones_BandEPass_WithReasons()
        {
            CollectionAssert.AreEqual(new[] { "A", "B", "D", "E" }, System.Array.ConvertAll(new System.Collections.Generic.List<CrystalSamples.Sample>(CrystalSamples.All).ToArray(), s => s.Name));
            Assert.IsTrue(CrystalSamples.TryGet("A", out var a)); StringAssert.Contains("NĂNG LƯỢNG", CrystalSamples.Rejection(a));
            Assert.IsTrue(CrystalSamples.TryGet("D", out var d)); StringAssert.Contains("NĂNG LƯỢNG", CrystalSamples.Rejection(d));
            Assert.IsTrue(CrystalSamples.TryGet("B", out var b)); Assert.IsEmpty(CrystalSamples.Rejection(b));
            Assert.IsTrue(CrystalSamples.TryGet("E", out var e)); Assert.IsEmpty(CrystalSamples.Rejection(e));
        }

        [Test]
        public void R06_ConsumesTheChosenStoneVariant()
        {
            var w = new WorldState(); var k = new KnowledgeState(w); var inv = new Inventory();
            var task = new RepairTaskEntry { id = "R06", weightUnits = 625, items = new[] { new RepairRequirement { item = "MAT04", amount = 1, consumed = true } }, output = "CRA05" };
            var m = new MachineState(w, new[] { task });
            inv.Add(new ItemId("MAT04"), 1, "B");
            inv.Add(new ItemId("MAT04"), 1, "E");
            Assert.IsTrue(m.TryComplete("R06", inv, k, out _, "E"));
            Assert.AreEqual(0, inv.Count(new ItemId("MAT04"), "E"));
            Assert.AreEqual(1, inv.Count(new ItemId("MAT04"), "B"));
        }

        [Test]
        public void Prologue_HoldsDayOneUntilDone_OnlyWithStory()
        {
            var w = new WorldState(); var t = new TimeManager();
            Assert.IsTrue(PrologueRules.IsActive(true, t, w));
            Assert.IsFalse(PrologueRules.IsActive(false, t, w), "Không có dữ liệu cốt truyện thì vào thẳng ngày 1");
            Assert.IsNotNull(PrologueRules.Hint(w));
            w.Set(StoryFlags.DiaryRead);
            Assert.IsNull(PrologueRules.Hint(w));
            Assert.IsTrue(PrologueRules.IsActive(true, t, w), "Còn chờ đoạn sau nhật ký");
            w.Set(PrologueRules.Done);
            Assert.IsFalse(PrologueRules.IsActive(true, t, w));
        }

        [Test]
        public void MissedSigns_ShowFoundOnes_AndHideTheRest()
        {
            var w = new WorldState();
            w.Set(StoryFlags.GuestBook);
            var lines = MissedSigns.Lines(w);
            Assert.AreEqual(1, lines.FindAll(l => l.Contains("Sổ khách")).Count);
            Assert.AreEqual(lines.Count - 1, lines.FindAll(l => l.EndsWith("???")).Count);
        }

        [Test]
        public void SeFlipPage_TurnsPlayedDayIntoRealDay()
        {
            var seq = new StorySequence { id = "SE", pages = new[] { new StoryPage { flipDay = true } } };
            var player = new StoryPlayer(); var ui = new StoryScreenState();
            Assert.IsTrue(player.Begin(seq, 3, SignalRules.RealDay(3, TimeManager.TotalDays)));
            player.Fill(ui);
            Assert.IsTrue(ui.Flipping);
            Assert.AreEqual(3, ui.FlipFromNumber); Assert.AreEqual(7, ui.FlipToNumber);
            Assert.AreEqual("Ngày thứ ba", ui.FlipFrom); Assert.AreEqual("Ngày thứ bảy", ui.FlipTo);
            ui.Clear();
            Assert.IsFalse(ui.Flipping);
        }

        [Test]
        public void SeFlip_OnEarlierDay_IsDayPlusFour()
        {
            var player = new StoryPlayer(); var ui = new StoryScreenState();
            player.Begin(new StorySequence { pages = new[] { new StoryPage { flipDay = true } } }, 1, SignalRules.RealDay(1, TimeManager.TotalDays));
            player.Fill(ui);
            Assert.AreEqual(5, ui.FlipToNumber, "GDD v3.4 §9.5: số lật = ngày đang chơi + 4");
        }

        [Test]
        public void Nolan_AwayAtNightUntilActThree()
        {
            Assert.IsTrue(NolanPresence.IsPresent(DayPhase.Day, false));
            Assert.IsFalse(NolanPresence.IsPresent(DayPhase.Night, false));
            Assert.IsTrue(NolanPresence.IsPresent(DayPhase.Night, true));
        }
    }
}
