using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Story;
using UnityEditor;

namespace SevenDays.Tests.EditMode
{
    /// <summary>Gợi ý ba bậc, thứ tự khóa R07, lõi mài kỹ, đêm cuối (GDD v3.4 §4.2, §5.3, §5.6, §5.7).</summary>
    public class PolishTests
    {
        [Test]
        public void HintLadder_PageThenRuleThenSpot()
        {
            var t = new RepairTaskEntry { id = "R07", title = "Lắp lõi", hintRule = "QUY", hintSpot = "CHỖ" };
            Assert.AreEqual(0, RepairHints.Level(false, 100f), "Chưa sai thì chưa gợi ý");
            Assert.AreEqual(1, RepairHints.Level(true, 0f));
            Assert.AreEqual(2, RepairHints.Level(true, 15f));
            Assert.AreEqual(3, RepairHints.Level(true, 30f));
            StringAssert.Contains("trang “Lắp lõi”", RepairHints.Text(t, 1));
            StringAssert.DoesNotContain("QUY", RepairHints.Text(t, 1));
            StringAssert.Contains("QUY", RepairHints.Text(t, 2));
            StringAssert.DoesNotContain("CHỖ", RepairHints.Text(t, 2));
            StringAssert.Contains("CHỖ", RepairHints.Text(t, 3));
        }

        [Test]
        public void Catalog_EveryTaskToRepairHasHints()
        {
            var cat = AssetDatabase.LoadAssetAtPath<RepairCatalog>("Assets/_Project/Data/Repair/RepairCatalog.asset");
            int n = 0;
            foreach (var t in cat.Tasks)
            {
                if (t.preInstalled) continue;
                n++;
                Assert.IsNotEmpty(t.hintRule, t.id); Assert.IsNotEmpty(t.hintSpot, t.id);
            }
            Assert.AreEqual(12, n);
        }

        [Test]
        public void R07_LocksReverseOfR05()
        {
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, CoreLockOrder.Order);
            Assert.AreEqual(2, CoreLockOrder.Next(0));
            Assert.AreEqual(0, CoreLockOrder.Next(2));
            Assert.AreEqual(-1, CoreLockOrder.Next(3));
        }

        [Test]
        public void R06_FineGrind_GivesFineCore_WhichWidensR08()
        {
            var w = new WorldState(); var k = new KnowledgeState(w); var inv = new Inventory();
            var task = new RepairTaskEntry { id = "R06", weightUnits = 625, items = new[] { new RepairRequirement { item = "MAT04", amount = 1, consumed = true } }, output = "CRA05" };
            var m = new MachineState(w, new[] { task });
            inv.Add(new ItemId("MAT04"), 1, "B");
            Assert.IsTrue(m.TryComplete("R06", inv, k, out _, "B", CraftQuality.Fine));
            Assert.AreEqual(1, inv.Count(new ItemId("CRA05"), CraftQuality.Fine));
            Assert.AreEqual(0, inv.Count(new ItemId("CRA05")));
            // GDD v3.4 §5.9: lõi B kỹ (b = 5) đạt thêm (75,75), lõi B chuẩn thì không.
            Assert.IsFalse(CalibrationRules.Passes(75, 75, false, false, false));
            Assert.IsTrue(CalibrationRules.Passes(75, 75, false, true, false));
        }

        [Test]
        public void EnergyStones_EachSampleHasItsOwnPicture()
        {
            var seen = new System.Collections.Generic.HashSet<UnityEngine.Texture2D>();
            foreach (var v in new[] { "A", "B", "D", "E" }) Assert.IsTrue(seen.Add(HybridArt.Get(HybridArt.IdOf("MAT04", v))), "Mẫu " + v + " trùng hình với mẫu khác");
        }

        [Test]
        public void LastNight_OnlyNightOfFinalDay()
        {
            Assert.IsTrue(LastNightPhenomenon.IsLastNight(TimeManager.TotalDays, DayPhase.Night));
            Assert.IsFalse(LastNightPhenomenon.IsLastNight(TimeManager.TotalDays, DayPhase.Day));
            Assert.IsFalse(LastNightPhenomenon.IsLastNight(TimeManager.TotalDays - 1, DayPhase.Night));
        }

        [Test]
        public void Movement_SideKeysStrafe_NotTurn()
        {
            var right = SevenDays.Presentation.Player.PlayerController.LocalWish(new UnityEngine.Vector2(1f, 0f));
            var left = SevenDays.Presentation.Player.PlayerController.LocalWish(new UnityEngine.Vector2(-1f, 0f));
            Assert.AreEqual(1f, right.x, 1e-4f, "D phải bước sang phải"); Assert.AreEqual(0f, right.z, 1e-4f);
            Assert.AreEqual(-1f, left.x, 1e-4f, "A phải bước sang trái"); Assert.AreEqual(0f, left.z, 1e-4f);
            Assert.AreEqual(90f, SevenDays.Presentation.Player.PlayerController.VisualYaw(new UnityEngine.Vector2(1f, 0f)), 1e-3f);
            Assert.AreEqual(0f, SevenDays.Presentation.Player.PlayerController.VisualYaw(new UnityEngine.Vector2(0f, 1f)), 1e-3f, "W: quay lưng về camera");
            Assert.AreEqual(180f, UnityEngine.Mathf.Abs(SevenDays.Presentation.Player.PlayerController.VisualYaw(new UnityEngine.Vector2(0f, -1f))), 1e-3f, "S: quay mặt theo hướng đi, không trượt lùi");
        }
    }
}
