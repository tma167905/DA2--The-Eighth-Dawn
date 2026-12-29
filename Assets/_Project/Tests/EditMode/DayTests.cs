using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using UnityEditor;

namespace SevenDays.Tests.EditMode
{
    public class DayTests
    {
        static DayEventCatalog Cat() => AssetDatabase.LoadAssetAtPath<DayEventCatalog>("Assets/_Project/Data/Config/DayEventCatalog.asset");

        [Test]
        public void Tutorial_ActiveOnlyDay1Opening_UntilR05Done_AndWhenEnabled()
        {
            var w = new WorldState(); var t = new TimeManager();
            var on = new TutorialSettings { Enabled = true };
            Assert.AreEqual(DayPhase.DayOpening, t.Phase);
            Assert.IsTrue(TutorialRules.IsActive(on, t, w));
            Assert.IsFalse(TutorialRules.IsActive(new TutorialSettings { Enabled = false }, t, w));
            w.Set(new FlagId("R05Completed"));
            Assert.IsFalse(TutorialRules.IsActive(on, t, w));
        }

        [Test]
        public void Tutorial_StepsAdvanceOneAtATime_FromFlags()
        {
            var w = new WorldState();
            StringAssert.Contains("quả cầu năng lượng", TutorialRules.CurrentStep(w));
            w.Set(new FlagId("Tut_AtBay"));
            StringAssert.Contains("chốt", TutorialRules.CurrentStep(w));
            w.Set(new FlagId("R05_LatchesOpen")); w.Set(new FlagId("R05Completed"));
            Assert.IsNull(TutorialRules.CurrentStep(w));
        }

        [Test]
        public void DayEvent_FiresOnce_AndSurvivesRestore()
        {
            var w = new WorldState();
            Assert.IsEmpty(Cat().Events, "GDD v3.4 không có sự kiện sáng: Rowan không nói vọng tới căn cứ");
            var cat = UnityEngine.ScriptableObject.CreateInstance<DayEventCatalog>();
            cat.EditorSet(new DayTitleEntry[0], new[] { new DayEventEntry { day = 1, id = "T", speaker = "A", text = "B" } });
            Assert.IsTrue(DayEventLogic.TryTrigger(cat, w, 1, out var ev));
            Assert.AreEqual("B", ev.text);
            Assert.IsFalse(DayEventLogic.TryTrigger(cat, w, 1, out _));
            var w2 = new WorldState(); w2.Restore(w.Snapshot());
            Assert.IsFalse(DayEventLogic.TryTrigger(cat, w2, 1, out _), "Continue không lặp sự kiện");
            Assert.IsFalse(DayEventLogic.TryTrigger(cat, w, 2, out _), "Ngày không có sự kiện");
        }

        [Test]
        public void Catalog_ShowsNolansFakeCountdown()
        {
            var c = Cat();
            Assert.AreEqual(3, c.Titles.Length);
            Assert.AreEqual("Ngày đầu tiên", c.Titles[0].title); Assert.AreEqual("Còn 7 ngày", c.Titles[0].subtitle);
            Assert.AreEqual("Ngày thứ ba", c.Titles[2].title); Assert.AreEqual("Còn 5 ngày", c.Titles[2].subtitle);
        }

        [Test]
        public void DailyGoals_FollowProgress()
        {
            var w = new WorldState(); var k = new KnowledgeState(w);
            StringAssert.StartsWith("Nhiệm vụ 1:", DailyGoals.Compute(w, k).Label);
            StringAssert.Contains("lõi cũ", DailyGoals.Compute(w, k).Main);
            w.Set(new FlagId("R05Completed"));
            Assert.AreEqual("Nhiệm vụ 2: Đến gặp Felix ở khu định cư để xin hai công tắc", DailyGoals.Compute(w, k).Label);
            w.Set(GiftFlags.Switches);
            StringAssert.Contains("công tắc", DailyGoals.Compute(w, k).Main);
            w.Set(new FlagId("R17Completed"));
            StringAssert.Contains("Rowan", DailyGoals.Compute(w, k).Main);
            k.UnlockBook(new BookId("BOOK01")); w.Set(GiftFlags.Alloy);
            StringAssert.Contains("bánh răng", DailyGoals.Compute(w, k).Main);
        }

        [Test]
        public void DailyGoals_NumbersGoUp_AndNeverShowInternalCodes()
        {
            var w = new WorldState(); var k = new KnowledgeState(w);
            int last = 0;
            void Check()
            {
                var g = DailyGoals.Compute(w, k);
                Assert.AreEqual(last + 1, g.Number, g.Label); last = g.Number;
                StringAssert.DoesNotMatch(@"[A-Z]+\d\d", g.Label);
                Assert.IsNotEmpty(g.Target);
            }
            void Done(string id) { w.Set(new FlagId(id + "Completed")); Check(); }
            Check(); Done("R05");
            w.Set(GiftFlags.Switches); Check(); Done("R17");
            k.UnlockBook(new BookId("BOOK01")); Check();
            w.Set(GiftFlags.Alloy); Check(); Done("R03"); Done("R02"); Done("R01");
            k.UnlockBook(new BookId("BOOK02")); Check(); Done("R18"); Done("R19"); Done("R20");
            w.Set(GiftFlags.Oil); Check(); Done("R04");
            k.UnlockBook(new BookId("BOOK03")); Check(); Done("R06"); Done("R07"); Done("R08");
            Assert.AreEqual(19, last);
        }

        [Test]
        public void GoalLog_KeepsOldGoals_AndAppendsNewOnesWithNextNumber()
        {
            var w = new WorldState(); var k = new KnowledgeState(w);
            System.Func<System.Collections.Generic.List<DailyGoals.Goal>> Now = () => { GoalLog.Sync(w, DailyGoals.Open(w, k)); return GoalLog.Numbered(w, DailyGoals.Open(w, k)); };
            var first = Now();
            for (int i = 0; i < first.Count; i++) Assert.AreEqual(i + 1, first[i].Number);
            StringAssert.Contains("lõi cũ", first[0].Text);
            var felix = first.Find(g => g.Target == "npc:NPC02"); var rowan = first.Find(g => g.Target == "npc:NPC01");
            w.Set(new FlagId("Met_NPC02"));
            Assert.AreEqual(felix.Number, Now().Find(g => g.Target == "switchbox").Number, "Cùng việc đổi chặng thì giữ số");
            w.Set(GiftFlags.Switches);   // mở việc thay công tắc (số 3 trong cốt truyện)
            var list = Now(); var added = list[list.Count - 1];
            StringAssert.Contains("công tắc", added.Text); Assert.AreEqual(first.Count + 1, added.Number);
            Assert.AreEqual(rowan.Number, list.Find(g => g.Target == "npc:NPC01").Number, "Việc cũ giữ nguyên số");
            for (int i = 1; i < list.Count; i++) Assert.Greater(list[i].Number, list[i - 1].Number);
            // Nạp bản lưu: cùng thứ tự, cùng số.
            var loaded = new WorldState(); loaded.Restore(w.Snapshot());
            var again = GoalLog.Numbered(loaded, DailyGoals.Open(loaded, new KnowledgeState(loaded)));
            CollectionAssert.AreEqual(list.ConvertAll(g => g.Label), again.ConvertAll(g => g.Label));
            // Tấm kim loại hỏng: việc đổi tấm là việc mới, không lấy lại số cũ.
            int top = added.Number;
            AlloyTrial.Take(w, 0); Now(); AlloyTrial.Spoil(w);
            list = Now(); StringAssert.Contains("đổi tấm", list[list.Count - 1].Text); Assert.Greater(list[list.Count - 1].Number, top);
        }

        [Test]
        public void Prompt_NamesKeyOnlyWhenAsked()
        {
            Assert.AreEqual("Bấm phím E để đọc nhật ký", PlayerText.Prompt("E — Đọc nhật ký", true));
            Assert.AreEqual("Đọc nhật ký", PlayerText.Prompt("E — Đọc nhật ký", false));
        }
    }
}
