using System.Linq;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Save;
using UnityEditor;

namespace SevenDays.Tests.EditMode
{
    public class RepairTests
    {
        static RepairCatalog Cat() => AssetDatabase.LoadAssetAtPath<RepairCatalog>("Assets/_Project/Data/Repair/RepairCatalog.asset");

        static (MachineState m, WorldState w, Inventory inv, KnowledgeState k) Make()
        {
            var w = new WorldState();
            return (new MachineState(w, Cat().Tasks), w, new Inventory(), new KnowledgeState(w));
        }

        [Test]
        public void Catalog_Has24Tasks_WeightsSumTo10000_AndLevelCounts()
        {
            var t = Cat().Tasks;
            Assert.AreEqual(24, t.Length);
            Assert.AreEqual(RepairCatalog.TotalUnits, t.Sum(x => x.weightUnits));
            Assert.AreEqual(10, t.Count(x => x.level == 1)); Assert.AreEqual(8, t.Count(x => x.level == 2)); Assert.AreEqual(6, t.Count(x => x.level == 3));
            Assert.AreEqual(1500, t.Where(x => x.module == "M01").Sum(x => x.weightUnits));
            Assert.AreEqual(2500, t.Where(x => x.module == "M02").Sum(x => x.weightUnits));
            Assert.AreEqual(1500, t.Where(x => x.module == "M03").Sum(x => x.weightUnits));
            Assert.AreEqual(1000, t.Where(x => x.module == "M04").Sum(x => x.weightUnits));
            Assert.AreEqual(1500, t.Where(x => x.module == "M05").Sum(x => x.weightUnits));
            Assert.AreEqual(2000, t.Where(x => x.module == "M06").Sum(x => x.weightUnits));
        }

        [Test]
        public void NewRun_StartsAt45Percent_With12TasksLeft()
        {
            var (m, w, _, _) = Make();
            Assert.AreEqual(4500, m.ProgressUnits());
            Assert.AreEqual(12, m.Tasks.Count(t => !m.IsCompleted(t.id)));
            Assert.IsTrue(w.IsSet(new FlagId("R16Completed")));
            m.Restore(null);   // save cũ chưa ghi các việc làm sẵn
            Assert.AreEqual(4500, m.ProgressUnits());
        }

        [Test]
        public void MissingToStart_ListsSuppliesWithPlace_AndAgreesWithFinish()
        {
            var (m, w, inv, k) = Make();
            foreach (var id in new[] { "R05", "R17", "R03", "R02", "R01", "R18", "R19", "R20", "R04", "R06", "R07", "R08" })
            {
                Cat().TryGet(id, out var t);
                m.Begin(id);
                foreach (var s in m.MissingToStart(id, inv, k))
                {
                    Assert.IsNotEmpty(RepairSupplies.Where(s.Id), id + " cần " + s.Id + " nhưng không chỉ chỗ kiếm");
                    Assert.IsFalse(m.TryComplete(id, inv, k, out _), id + " báo thiếu thì không được hoàn tất");
                    if (s.IsBook) k.UnlockBook(new BookId(s.Id)); else inv.Add(new ItemId(s.Id), s.Need - s.Have, s.Id == "MAT04" ? "B" : "");
                }
                Assert.IsEmpty(m.MissingToStart(id, inv, k), id);
                Assert.IsTrue(m.TryComplete(id, inv, k, out var miss, id == "R06" ? "B" : null), id + ": " + string.Join("; ", miss));
                Assert.IsEmpty(m.MissingToStart(id, inv, k), id + " đã xong thì không đòi gì nữa");
            }
        }

        [Test]
        public void TestMode_TopUp_CoversEveryTask_WithoutPilingUp()
        {
            var (m, _, inv, k) = Make();
            foreach (var b in new[] { "BOOK01", "BOOK02", "BOOK03" }) k.UnlockBook(new BookId(b));
            foreach (var id in new[] { "R05", "R17", "R03", "R02", "R01", "R18", "R19", "R20", "R04", "R06", "R07", "R08" })
            {
                RepairSupplies.TopUp(m, inv);
                int total = inv.Stacks().Sum(s => s.Amount);
                RepairSupplies.TopUp(m, inv);
                Assert.AreEqual(total, inv.Stacks().Sum(s => s.Amount), "Bù lần hai không được cộng thêm");
                Assert.IsTrue(m.Begin(id), id);
                Assert.IsTrue(m.TryComplete(id, inv, k, out var miss, id == "R06" ? "B" : null), id + ": " + string.Join("; ", miss));
            }
        }

        [Test]
        public void Practice_EveryTaskCanBeDoneRightAway_AndRedone()
        {
            var (m, _, inv, k) = Make();
            foreach (var b in new[] { "BOOK01", "BOOK02", "BOOK03" }) k.UnlockBook(new BookId(b));
            var ids = m.Tasks.Where(t => !t.preInstalled).Select(t => t.id).Reverse().ToArray();   // ngược thứ tự: việc khó trước
            Assert.AreEqual(12, ids.Length);
            foreach (var id in ids.Concat(ids))
            {
                m.Restore(RepairSupplies.ReadyFor(m, id, ids));
                RepairSupplies.TopUp(m, inv, true);
                Assert.IsFalse(m.IsCompleted(id), id);
                Assert.IsEmpty(m.MissingToStart(id, inv, k), id);
                Assert.IsTrue(m.Begin(id), id);
                Assert.IsTrue(m.TryComplete(id, inv, k, out var miss, id == "R06" ? "B" : null), id + ": " + string.Join("; ", miss));
            }
            m.Restore(RepairSupplies.ReadyFor(m, "R05", null));
            Assert.IsFalse(m.IsCompleted("R17"), "Chưa thử thì không tự hoàn tất việc không liên quan");
            m.Restore(RepairSupplies.ReadyFor(m, "", ids));
            Assert.IsTrue(m.Tasks.All(t => m.IsCompleted(t.id)), "Sửa xong hết thì khởi động được cỗ máy");
        }

        [Test]
        public void CalibrationHint_LeadsToPassingSettings()
        {
            // Làm đúng câu gợi ý bậc 2: quá nóng thì tăng K, nhiệt đạt mà ổn định thấp thì hạ K; từ P nào cũng phải tới đích.
            Cat().TryGet("R08", out var r8);
            StringAssert.Contains("Quá nóng thì tăng K", r8.hintRule);
            foreach (int p in new[] { 75, 80, 85 })
            {
                int k = 50, steps = 0;
                while (!CalibrationRules.Passes(p, k, false, false, false) && steps++ < 20)
                    k += CalibrationRules.Heat(p, k) > CalibrationRules.HMax ? 5 : -5;
                Assert.Less(steps, 20, "P = " + p + " không tới đích, dừng ở K = " + k);
            }
        }

        [Test]
        public void StoryOrder_IsPlayable_AndReaches100()
        {
            var (m, _, _, _) = Make();
            foreach (var id in new[] { "R05", "R17", "R03", "R02", "R01", "R18", "R19", "R20", "R04", "R06", "R07", "R08" })
            {
                Assert.IsTrue(m.Begin(id), id + ": " + string.Join("; ", m.MissingPrerequisites(id)));
                if (id == "R08") Assert.AreEqual(93.75f, m.ProgressPercent(), 0.001f);
                m.ForceComplete(id);
            }
            Assert.AreEqual(100f, m.ProgressPercent(), 0.001f);
        }

        [Test]
        public void Prerequisites_ReferenceExistingTasks_AndRowsMatchGdd()
        {
            var ids = Cat().Tasks.Select(x => x.id).ToHashSet();
            foreach (var t in Cat().Tasks) foreach (var p in t.prerequisites) Assert.IsTrue(ids.Contains(p), t.id + " → " + p);
            Cat().TryGet("R08", out var r8); CollectionAssert.AreEqual(new[] { "R07" }, r8.prerequisites);
            Cat().TryGet("R16", out var r16); Assert.AreEqual(2, r16.items[0].amount);
        }

        [Test]
        public void T_IsRecomputedFromStatus_Weighted()
        {
            var (m, _, _, _) = Make();
            Assert.AreEqual(4500, m.ProgressUnits());
            m.ForceComplete("R05"); m.ForceComplete("R03");
            Assert.AreEqual(4500 + 625 + 375, m.ProgressUnits());
            Assert.AreEqual(55f, m.ProgressPercent(), 0.001f);
        }

        [Test]
        public void R05_CompletesWithoutItems_AndMirrorsFlag()
        {
            var (m, w, inv, k) = Make();
            Assert.IsTrue(m.Begin("R05"));
            Assert.AreEqual(RepairStatus.InProgress, m.Status("R05"));
            Assert.IsTrue(m.TryComplete("R05", inv, k, out _));
            Assert.IsTrue(w.IsSet(new FlagId("R05Completed")));
        }

        [Test]
        public void R03_NeedsBookAndItem_ConsumesOnceAtomically()
        {
            var (m, w, inv, k) = Make();
            m.Begin("R03");
            Assert.IsFalse(m.TryComplete("R03", inv, k, out var miss));
            Assert.AreEqual(2, miss.Count, "Liệt kê hết: sách + vật phẩm");
            inv.Add(new ItemId("CRA02"), 1);
            Assert.IsFalse(m.TryComplete("R03", inv, k, out _), "Thiếu sách");
            Assert.AreEqual(1, inv.Count(new ItemId("CRA02")), "Không trừ khi thất bại");
            k.UnlockBook(new BookId("BOOK01"));
            Assert.IsTrue(m.TryComplete("R03", inv, k, out _));
            Assert.AreEqual(0, inv.Count(new ItemId("CRA02")));
            Assert.IsTrue(m.MaterialConsumed("R03") && m.EverCompleted("R03"));
            Assert.IsFalse(m.TryComplete("R03", inv, k, out _), "Không hoàn tất hai lần");
        }

        [Test]
        public void Dependencies_BlockBegin_AndConfirm()
        {
            var (m, _, inv, k) = Make();
            Assert.IsFalse(m.Begin("R04"));
            CollectionAssert.AreEquivalent(new[] { $"Cần xong việc “{m.TaskName("R01")}” trước", $"Cần xong việc “{m.TaskName("R02")}” trước", $"Cần xong việc “{m.TaskName("R03")}” trước", $"Cần xong việc “{m.TaskName("R20")}” trước" }, m.MissingPrerequisites("R04"));
            m.ForceComplete("R01"); m.ForceComplete("R02"); m.ForceComplete("R03"); m.ForceComplete("R20");
            Assert.IsTrue(m.Begin("R04"));
        }

        [Test]
        public void SnapshotRestore_RebuildsDerivedFlags()
        {
            var (m, w, inv, k) = Make();
            m.ForceComplete("R05");
            var dto = m.Snapshot();
            var w2 = new WorldState(); var m2 = new MachineState(w2, Cat().Tasks);
            w2.Set(new FlagId("R03Completed"));       // cờ lạc: phải bị xóa vì R03 chưa Completed
            m2.Restore(dto);
            Assert.IsTrue(m2.IsCompleted("R05")); Assert.IsTrue(w2.IsSet(new FlagId("R05Completed")));
            Assert.IsFalse(w2.IsSet(new FlagId("R03Completed")));
            Assert.AreEqual(4500 + 625, m2.ProgressUnits());
        }

        [Test]
        public void SaveMapper_RoundTripsRepair_AndV2FilesStillLoad()
        {
            var (m, w, inv, k) = Make();
            m.ForceComplete("R05");
            var t = new TimeManager(); var seed = new PlacementSeed(0); seed.Restore(5);
            var data = SaveMapper.Capture(t, w, seed, inv, "BASE", UnityEngine.Vector3.zero, 0f, m);
            Assert.AreEqual(3, data.Version);
            var w2 = new WorldState(); var m2 = new MachineState(w2, Cat().Tasks);
            SaveMapper.Apply(data, new TimeManager(), w2, new PlacementSeed(0), new Inventory(), m2);
            Assert.IsTrue(m2.IsCompleted("R05"));
            data.Repair = null;                         // như file v2
            var m3 = new MachineState(new WorldState(), Cat().Tasks);
            Assert.DoesNotThrow(() => SaveMapper.Apply(data, new TimeManager(), new WorldState(), new PlacementSeed(0), new Inventory(), m3));
        }

        [Test]
        public void LatchSequence_WrongOrderResets_ThenAllOpen()
        {
            var s = new LatchSequence(3);
            Assert.AreEqual(LatchSequence.Result.Opened, s.Press(0));
            Assert.AreEqual(LatchSequence.Result.Wrong, s.Press(2));
            Assert.AreEqual(0, s.Next);
            s.Press(0); s.Press(1);
            Assert.AreEqual(LatchSequence.Result.AllOpen, s.Press(2));
            Assert.IsTrue(s.AllOpen);
        }

        [Test]
        public void GearRules_ToleranceWrapsAround()
        {
            Assert.IsTrue(GearRules.Within(358f, 2f));
            Assert.IsTrue(GearRules.Within(95f, 90f)); Assert.IsFalse(GearRules.Within(96f, 90f));
            Assert.IsTrue(GearRules.Within(99f, 90f, GearRules.FineTolerance)); Assert.IsFalse(GearRules.Within(101f, 90f, GearRules.FineTolerance));
            Assert.IsFalse(GearRules.Within(0f, 180f));
            Assert.AreEqual(GearRules.TargetFromSeed(42), GearRules.TargetFromSeed(42));
            for (int s = 0; s < 50; s++) Assert.That(GearRules.TargetFromSeed(s), Is.InRange(30f, 330f));
        }
    }
}
