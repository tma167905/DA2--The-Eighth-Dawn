using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public class StoryTests
    {
        static readonly string[] Ids = { "R01", "R04", "R07", "R08" };

        sealed class Rig
        {
            public readonly WorldState World = new WorldState();
            public readonly EventBus Bus = new EventBus();
            public readonly TimeManager Time = new TimeManager();
            public readonly WatchTracker Watch;
            public readonly MachineState Machine;
            public readonly StoryBinder Binder;

            public Rig(bool trap = true)
            {
                World.Changed += (f, v) => Bus.Publish(new FlagChanged(f, v));
                Watch = new WatchTracker(World, trap);
                var tasks = new RepairTaskEntry[Ids.Length];
                for (int i = 0; i < Ids.Length; i++) tasks[i] = new RepairTaskEntry { id = Ids[i], weightUnits = 2500 };
                Machine = new MachineState(World, tasks);
                Binder = new StoryBinder(Bus, World, Watch, Time);
            }

            public void Finish(params string[] ids) { foreach (var id in ids) Machine.ForceComplete(id); }

            public void ToDay(int day)
            {
                while (Time.Day < day) { Time.ConfirmDayOpening(); Time.Rest(); Time.Rest(); Time.AcknowledgeDayEnd(); }
                Bus.Publish(new DayPhaseChanged(Time.Day, DayPhase.DayEnd, Time.Phase));
            }
        }

        // ---------- đồng hồ ----------

        [Test]
        public void Watch_FirstLoss_SpillThenNolanTakesIt_ThenAskedBack()
        {
            var r = new Rig();
            Assert.IsTrue(r.Watch.OnWrist);
            Assert.IsTrue(r.Watch.Spill());
            Assert.AreEqual(WatchLocation.OnTable, r.Watch.Location);
            Assert.IsFalse(r.Watch.NoticeMissing(), "Còn trên bàn thì chưa mất");
            r.Finish("R04");
            Assert.AreEqual(WatchLocation.NolanHas, r.Watch.Location);
            Assert.IsTrue(r.Watch.NoticeMissing());
            r.World.Set(StoryFlags.WatchAskedBack);   // hội thoại "Cho mình xin lại"
            Assert.IsTrue(r.Watch.OnWrist);
            Assert.IsFalse(r.World.IsSet(StoryFlags.WatchAskedBack), "Cờ tạm được gỡ");
            Assert.IsFalse(r.Watch.Spill(), "Dầu chỉ đổ một lần");
        }

        [Test]
        public void Watch_SurvivesSaveLoad_InEveryLocation()
        {
            foreach (WatchLocation where in System.Enum.GetValues(typeof(WatchLocation)))
            {
                var r = new Rig();
                if (where == WatchLocation.InSlot) r.Watch.InsertIntoSlot();
                else if (where != WatchLocation.OnWrist) r.Watch.Spill();
                if (where == WatchLocation.NolanHas) r.Finish("R04");
                var loaded = new WorldState(); loaded.Restore(r.World.Snapshot());
                Assert.AreEqual(where, new WatchTracker(loaded).Location);
            }
        }

        [Test]
        public void Watch_WithoutStoryData_NeverLeavesWrist_AndSlotIsReady()
        {
            var r = new Rig(trap: false);
            Assert.IsFalse(r.Watch.Spill()); Assert.IsFalse(r.Watch.InsertIntoSlot());
            r.Finish("R04", "R07");
            Assert.IsTrue(r.Watch.OnWrist); Assert.IsTrue(r.Watch.SlotReady);
            Assert.IsFalse(EndingRules.LeavesWatchBehind(r.Machine, r.Watch));
        }

        [Test]
        public void SlotReady_NeedsWatchInSlot_UntilConfrontation()
        {
            var r = new Rig();
            Assert.IsFalse(r.Watch.SlotReady);
            r.Watch.InsertIntoSlot();
            Assert.IsTrue(r.Watch.SlotReady);
            r.World.Set(StoryFlags.TrapDone); r.Watch.ReturnToWrist();
            Assert.IsTrue(r.Watch.SlotReady);
        }

        // ---------- rời căn cứ ----------

        [Test]
        public void LeavingBase_IsSafeBeforeR07_AndWhenWatchIsOnWrist()
        {
            var r = new Rig();
            r.Watch.Spill();
            r.Finish("R04");
            Assert.IsFalse(EndingRules.LeavesWatchBehind(r.Machine, r.Watch), "Đi tìm đá trước R07 không bị gì");
            r.Finish("R07");
            Assert.IsTrue(EndingRules.LeavesWatchBehind(r.Machine, r.Watch));
            r.Watch.ReturnToWrist();
            Assert.IsFalse(EndingRules.LeavesWatchBehind(r.Machine, r.Watch));
            r.Watch.InsertIntoSlot();
            Assert.IsTrue(EndingRules.LeavesWatchBehind(r.Machine, r.Watch), "Để lại trong khe cũng là bỏ quên");
        }

        [Test]
        public void LeavingBase_WhileWatchStillOnTable_IsNotPunished()
        {
            var r = new Rig();
            r.Finish("R07");
            r.Watch.Spill();
            Assert.IsFalse(EndingRules.LeavesWatchBehind(r.Machine, r.Watch));
        }

        // ---------- khởi động và kết thúc ----------

        [Test]
        public void Launch_LockedThenGambleThenSafe()
        {
            var r = new Rig();
            Assert.AreEqual(LaunchStatus.Locked, EndingRules.Launch(r.Machine, r.Watch, out var why));
            StringAssert.Contains("lõi năng lượng", why);
            r.Finish("R07");
            Assert.AreEqual(LaunchStatus.Locked, EndingRules.Launch(r.Machine, r.Watch, out why));
            StringAssert.Contains("2 việc", why);
            r.Finish("R01", "R04");
            Assert.AreEqual(LaunchStatus.Gamble, EndingRules.Launch(r.Machine, r.Watch, out _));
            r.Finish("R08");
            Assert.AreEqual(LaunchStatus.Safe, EndingRules.Launch(r.Machine, r.Watch, out _));
        }

        [Test]
        public void Launch_LockedWhileNolanHoldsWatch()
        {
            var r = new Rig();
            r.Watch.Spill();
            r.Finish("R01", "R04", "R07", "R08");
            Assert.AreEqual(LaunchStatus.Locked, EndingRules.Launch(r.Machine, r.Watch, out var why));
            StringAssert.Contains("đồng hồ", why);
        }

        [TestCase(LaunchStatus.Safe, false, true, true, EndingId.TogetherHome)]
        [TestCase(LaunchStatus.Safe, false, true, false, EndingId.AloneHome)]
        [TestCase(LaunchStatus.Safe, false, false, true, EndingId.AloneHome)]
        [TestCase(LaunchStatus.Gamble, true, true, true, EndingId.TogetherHome)]
        [TestCase(LaunchStatus.Gamble, false, true, true, EndingId.Stranded)]
        [TestCase(LaunchStatus.Locked, true, true, true, EndingId.None)]
        public void Resolve_PicksEnding(LaunchStatus status, bool lucky, bool withNolan, bool truth, EndingId expected)
            => Assert.AreEqual(expected, EndingRules.Resolve(status, lucky, withNolan, truth));

        [Test]
        public void Gamble_IsFixedPerSeed_AndNearItsChance()
        {
            int wins = 0;
            for (int seed = 0; seed < 4000; seed++)
            {
                bool win = EndingRules.GambleSucceeds(seed);
                Assert.AreEqual(win, EndingRules.GambleSucceeds(seed));
                if (win) wins++;
            }
            Assert.That(wins / 4000f, Is.InRange(0.69f, 0.76f));
        }

        // ---------- tín hiệu ----------

        [TestCase(1, 43, "Còn 7 ngày", "Còn 3 ngày")]
        [TestCase(2, 29, "Còn 6 ngày", "Còn 2 ngày")]
        [TestCase(3, 14, "Còn 5 ngày", "Đêm nay")]
        public void ThreeDayRun_SignalTellsTheTruth(int day, int percent, string shown, string truth)
        {
            Assert.AreEqual(percent, (int)System.Math.Round(100f * SignalRules.Signal(day, 0f, 3)));
            Assert.AreEqual(shown, SignalRules.DaysLeft(day, 3, false));
            Assert.AreEqual(truth, SignalRules.DaysLeft(day, 3, true));
            Assert.AreEqual(day + 4, SignalRules.RealDay(day, 3));
        }

        [Test]
        public void Signal_FallsThroughTheDay_AndReachesZeroAtTheEnd()
        {
            Assert.Less(SignalRules.Signal(1, 0.5f, 3), SignalRules.Signal(1, 0f, 3));
            Assert.AreEqual(0f, SignalRules.Signal(3, 1f, 3), 0.0001f);
            var t = new TimeManager();
            int morning = SignalRules.SignalPercent(t);
            t.ConfirmDayOpening(); t.Rest();
            Assert.Less(SignalRules.SignalPercent(t), morning);
        }

        // ---------- sự thật, nhật ký, thẻ ----------

        [Test]
        public void Evidence_OpensRowanOnlyFromSecondDay()
        {
            var r = new Rig();
            r.World.Set(StoryFlags.GuestBook);
            Assert.IsFalse(r.World.IsSet(StoryFlags.HasEvidence));
            r.ToDay(2);
            Assert.IsTrue(r.World.IsSet(StoryFlags.HasEvidence));
        }

        [Test]
        public void Document_HidesTornPages_AndSetsReadFlagOnLastPage()
        {
            var doc = UnityEngine.ScriptableObject.CreateInstance<DocumentDefinition>();
            doc.EditorSet("DOC_T", "Thử", "ReadT", "", new[]
            {
                new DocumentPage { heading = "1", body = "a" }, new DocumentPage { heading = "2", body = "b" },
                new DocumentPage { heading = "3", body = "c", requiredFlag = "Found" },
            });
            var w = new WorldState(); var reader = new DocumentReader(w); var ui = new DocumentState();
            Assert.IsTrue(reader.Open(doc)); reader.Fill(ui);
            Assert.AreEqual(2, ui.PageCount);
            Assert.IsFalse(w.IsSet(new FlagId("ReadT")));
            reader.Turn(1); reader.Turn(1); reader.Fill(ui);
            Assert.AreEqual("2", ui.Heading); Assert.IsTrue(w.IsSet(new FlagId("ReadT"))); Assert.IsTrue(reader.JustFinished);
            reader.Close();
            w.Set(new FlagId("Found"));
            reader.Open(doc); reader.Fill(ui);
            Assert.AreEqual(3, ui.PageCount);
            UnityEngine.Object.DestroyImmediate(doc);
        }

        [Test]
        public void Diary_OpensTwoPagesAtOnce_AndEndsAtTheTornPages()
        {
            var doc = UnityEngine.ScriptableObject.CreateInstance<DocumentDefinition>();
            doc.EditorSetBook(UnityEngine.Texture2D.whiteTexture, null, null);
            doc.EditorSet("DOC_T", "Thử", "ReadT", "", new[]
            {
                new DocumentPage { heading = "1" }, new DocumentPage { heading = "2" }, new DocumentPage { heading = "3" }, new DocumentPage { heading = "4" },
                new DocumentPage { body = "rách", torn = true },
            });
            var w = new WorldState(); var reader = new DocumentReader(w); var ui = new DocumentState();
            reader.Open(doc); reader.Fill(ui);
            Assert.AreEqual(3, ui.PageCount); Assert.AreEqual("1", ui.Heading); Assert.AreEqual("2", ui.RightHeading); Assert.IsFalse(ui.Torn);
            reader.Turn(2); reader.Fill(ui);
            Assert.AreEqual("", ui.Heading); Assert.AreEqual("rách", ui.RightBody); Assert.IsTrue(ui.Torn); Assert.IsTrue(w.IsSet(new FlagId("ReadT")));
            UnityEngine.Object.DestroyImmediate(doc);
        }

        [Test]
        public void StoryPlayer_TurnsPages_AndFillsDayNames()
        {
            var p = new StoryPlayer(); var ui = new StoryScreenState();
            Assert.IsFalse(p.Begin(default(StorySequence), 1, 1));
            var pages = new[] { new StoryPage { heading = "{day}" }, new StoryPage { heading = "{realDay}", dawn = true } };
            Assert.IsTrue(p.Begin(new StorySequence { id = "x", pages = pages }, 3, 7));
            p.Fill(ui); Assert.AreEqual("Ngày thứ ba", ui.Heading);
            Assert.IsTrue(p.Next()); p.Fill(ui); Assert.AreEqual("Ngày thứ bảy", ui.Heading); Assert.IsTrue(ui.Dawn);
            Assert.IsFalse(p.Next()); Assert.IsFalse(p.Active);
        }

        [Test]
        public void Knowledge_UnlocksEachCardOnce()
        {
            var k = new KnowledgeProgress();
            Assert.IsTrue(k.Unlock(EndingId.LeftBehind)); Assert.IsFalse(k.Unlock(EndingId.LeftBehind)); Assert.IsFalse(k.Unlock(EndingId.None));
            k.Unlock(EndingId.TogetherHome);
            var again = new KnowledgeProgress(k.Mask);
            Assert.AreEqual(2, again.Count); Assert.IsTrue(again.Has(EndingId.TogetherHome)); Assert.IsFalse(again.Has(EndingId.Stranded));
        }

        [Test]
        public void Cooling_FirstLong_ThenShort()
        {
            var c = new CoolingTimer();
            Assert.AreEqual(0f, c.Remaining(5f));
            c.Start(10f); Assert.AreEqual(60f, c.Remaining(10f), 0.01f); Assert.AreEqual(0f, c.Remaining(70f), 0.01f);
            c.Start(70f); Assert.AreEqual(10f, c.Remaining(70f), 0.01f);
        }

        [Test]
        public void NolanNumbers_NeverPass_AndKnownFixAlwaysDoes()
        {
            foreach (bool e in new[] { false, true })
                foreach (bool fine in new[] { false, true })
                {
                    Assert.IsFalse(CalibrationRules.Passes(80, 95, e, fine, false));
                    Assert.IsTrue(CalibrationRules.Passes(80, 80, e, fine, false));
                }
        }
    }
}
