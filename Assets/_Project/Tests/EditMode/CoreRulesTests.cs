using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public class CoreRulesTests
    {
        [Test]
        public void Samples_OnlyBandEQualify()
        {
            var ok = "";
            foreach (var s in CrystalSamples.All) if (s.Qualifies) ok += s.Name;
            Assert.AreEqual("BE", ok);
        }

        [Test]
        public void Calibration_MatchesGddExamples()
        {
            Assert.AreEqual(54f, CalibrationRules.Heat(75, 65), 0.001f);
            Assert.AreEqual(90f, CalibrationRules.Stability(75, 70, false, false, false), 0.001f);
            Assert.IsTrue(CalibrationRules.Passes(75, 70, false, false, false));
            Assert.AreEqual(67.5f, CalibrationRules.Stability(80, 90, false, false, false), 0.001f);
            Assert.IsFalse(CalibrationRules.Passes(80, 90, false, false, false));
        }

        [Test]
        public void Calibration_EveryVariantHasASolution()
        {
            for (int v = 0; v < 8; v++)
            {
                bool e = (v & 1) != 0, fine = (v & 2) != 0, com = (v & 4) != 0, found = false;
                for (int p = CalibrationRules.PMin; p <= CalibrationRules.PMax; p += CalibrationRules.Step)
                    for (int k = CalibrationRules.KMin; k <= CalibrationRules.KMax; k += CalibrationRules.Step)
                        found |= CalibrationRules.Passes(p, k, e, fine, com);
                Assert.IsTrue(found, "biến thể " + v);
            }
        }

        [Test]
        public void TaskOutput_IsGrantedOnceOnFirstCompletion()
        {
            var world = new WorldState();
            var task = new RepairTaskEntry { id = "R06", module = "M02", weightUnits = 625, prerequisites = new string[0], books = new string[0], output = "CRA05",
                items = new[] { new RepairRequirement { item = "MAT04", variant = "", amount = 1, consumed = true } } };
            var machine = new MachineState(world, new[] { task });
            var inv = new Inventory();
            inv.Add(new ItemId("MAT04"), 1);
            machine.Begin("R06");
            Assert.IsTrue(machine.TryComplete("R06", inv, new KnowledgeState(world), out _));
            Assert.AreEqual(0, inv.Available(new ItemId("MAT04")));
            Assert.AreEqual(1, inv.Available(new ItemId("CRA05")));
            Assert.IsFalse(machine.TryComplete("R06", inv, new KnowledgeState(world), out _));
            Assert.AreEqual(1, inv.Available(new ItemId("CRA05")));
        }
    }
}
