using System.Linq;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using UnityEditor;

namespace SevenDays.Tests.EditMode
{
    public class DialogueTests
    {
        static DialogueDefinition Rowan() => AssetDatabase.LoadAssetAtPath<DialogueDefinition>("Assets/_Project/Data/Dialogue/Dialogue_NPC01_Rowan.asset");

        static (DialogueRunner r, WorldState w, KnowledgeState k) Make()
        {
            var w = new WorldState(); var k = new KnowledgeState(w);
            return (new DialogueRunner(w, k), w, k);
        }

        static int Idx(DialogueRunner r, string text) { for (int i = 0; i < r.ChoiceTexts.Count; i++) if (r.ChoiceTexts[i] == text) return i; return -1; }

        [Test]
        public void FirstMeeting_ThenMenu_OnReturn()
        {
            var (r, w, _) = Make();
            Assert.IsTrue(r.Begin(Rowan()));
            StringAssert.Contains("tới một mình", r.Text);
            r.End();
            Assert.IsTrue(r.Begin(Rowan()));
            StringAssert.DoesNotContain("tới một mình", r.Text);
        }

        [Test]
        public void BooksTopic_GivesCL02_AndAcceptsQ04_OnlyOnce()
        {
            var (r, w, k) = Make();
            r.Begin(Rowan());
            r.Choose(Idx(r, "Tôi tìm sách về cơ khí."));
            Assert.IsTrue(k.HasClue(new ClueId("CL02")));
            Assert.AreEqual(QuestStatus.InProgress, QuestRules.StatusOf(w, "Q04"));
            int flags = w.Count;
            r.Choose(Idx(r, DialogueRunner.OtherText));
            r.Choose(Idx(r, "Tôi tìm sách về cơ khí."));
            Assert.AreEqual(flags, w.Count, "Hỏi lại không thêm trạng thái");
        }

        [Test]
        public void Truth_AskedOnlyWithEvidence_AndGivesPage2()
        {
            const string ask = "Anh biết gì về tôi?";
            var (r, w, _) = Make();
            r.Begin(Rowan());
            Assert.AreEqual(-1, Idx(r, ask));
            r.End();
            w.Set(StoryFlags.HasEvidence);
            r.Begin(Rowan());
            r.Choose(Idx(r, ask));
            Assert.IsTrue(w.IsSet(StoryFlags.TruthKnown)); Assert.IsTrue(w.IsSet(StoryFlags.Page2));
            StringAssert.DoesNotContain("Nolan", r.Text, "Rowan chưa nói tên, để người chơi tự nhận ra");
            r.Choose(Idx(r, "…Nolan?"));
            r.Choose(Idx(r, "Còn bao lâu nữa?"));
            StringAssert.Contains("Mai là ngày thứ bảy", r.Text);
        }

        [Test]
        public void StoneTopic_GivesBook03()
        {
            var (r, _, k) = Make();
            r.Begin(Rowan());
            r.Choose(Idx(r, "Có cuốn nào nói về đá phát sáng không?"));
            Assert.IsTrue(k.HasBook(new BookId("BOOK03")));
        }

        [Test]
        public void Felix_GivesItemsAfterQuests_AndTradesTwoFruitsForOil()
        {
            var w = new WorldState(); var bus = new EventBus(); var inv = new Inventory();
            w.Changed += (f, v) => bus.Publish(new FlagChanged(f, v));
            inv.Changed += (id, d) => bus.Publish(new InventoryChanged(id, d));
            var r = new DialogueRunner(w, new KnowledgeState(w));
            var felix = AssetDatabase.LoadAssetAtPath<DialogueDefinition>("Assets/_Project/Data/Dialogue/Dialogue_NPC02_Felix.asset");
            using (new GiftBinder(bus, w, inv))
            {
                System.Action<string> Ask = text => { Assert.IsTrue(r.Begin(felix)); int i = Idx(r, text); Assert.GreaterOrEqual(i, 0, text); r.Choose(i); r.End(); };
                // GDD v3.4 §3.3: hỏi chỉ dẫn tới Q01/Q02; làm xong nhiệm vụ mới nhận đồ.
                Ask("Tôi cần hai công tắc cho bảng điều khiển."); Ask("Anh có tấm hợp kim nào không?");
                Assert.AreEqual(0, inv.Stacks().Count(), "Hỏi thôi chưa nhận gì");
                w.Set(VillageFlags.Q01Done); w.Set(VillageFlags.Q02Done);
                Assert.AreEqual(2, inv.Count(new ItemId("COM03"))); Assert.AreEqual(1, inv.Count(new ItemId("CON01"))); Assert.AreEqual(1, inv.Count(new ItemId("MAT01")));
                r.Begin(felix);
                Assert.AreEqual(-1, Idx(r, "Anh có tấm hợp kim nào không?")); Assert.AreEqual(-1, Idx(r, "Đổi hai quả phát sáng lấy lọ dầu nhé."));
                r.End();
                inv.Add(new ItemId("AUX01"), 1); Assert.IsFalse(w.IsSet(GiftFlags.HasTwoFruits));
                inv.Add(new ItemId("AUX01"), 1);
                Ask("Đổi hai quả phát sáng lấy lọ dầu nhé.");
                Assert.AreEqual(0, inv.Count(new ItemId("AUX01"))); Assert.AreEqual(1, inv.Count(new ItemId("CON02")));
            }
        }

        [Test]
        public void BranchNodes_HaveOtherBackThanks_AndExitFinishes()
        {
            var (r, _, _) = Make();
            r.Begin(Rowan());
            r.Choose(Idx(r, "Kim loại tốt tìm ở đâu?"));
            r.Choose(Idx(r, "Nhận biết thế nào?"));
            Assert.GreaterOrEqual(Idx(r, DialogueRunner.OtherText), 0);
            Assert.GreaterOrEqual(Idx(r, DialogueRunner.BackText), 0);
            r.Choose(Idx(r, DialogueRunner.BackText));
            StringAssert.Contains("Bãi phế liệu", r.Text);
            r.Choose(Idx(r, DialogueRunner.ThanksText));
            Assert.IsTrue(r.IsFinished);
            StringAssert.Contains("Đi cẩn thận", r.Text);
        }

        [Test]
        public void Q04_CompletesWhenBook01Read()
        {
            var w = new WorldState(); var bus = new EventBus();
            using (new QuestBinder(bus, w))
            {
                bus.Publish(new BookRead(new BookId("BOOK01")));
                Assert.AreEqual(QuestStatus.Completed, QuestRules.StatusOf(w, "Q04"));
            }
        }
    }
}
