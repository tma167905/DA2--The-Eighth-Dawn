using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public sealed class MechanicsRulesTests
    {
        [Test]
        public void Plate_ToleranceIsFiveCmStandardTenCmFine()
        {
            Assert.IsTrue(PlateRules.Within(0.03f, 0.04f));                          // đúng 5 cm
            Assert.IsFalse(PlateRules.Within(0.06f, 0f));
            Assert.IsTrue(PlateRules.Within(0.06f, 0f, PlateRules.FineToleranceCm));
            Assert.IsFalse(PlateRules.Within(0.11f, 0f, PlateRules.FineToleranceCm));
        }

        [Test]
        public void FineCraftedPart_SatisfiesTaskAndIsConsumed()
        {
            var world = new WorldState();
            var task = new RepairTaskEntry { id = "R01", module = "M01", weightUnits = 375, prerequisites = new string[0], books = new string[0],
                items = new[] { new RepairRequirement { item = "CRA01", variant = "", amount = 1, consumed = true } } };
            var machine = new MachineState(world, new[] { task });
            var inv = new Inventory();
            inv.Add(new ItemId("CRA01"), 1, CraftQuality.Fine);
            machine.Begin("R01");
            Assert.IsTrue(machine.TryComplete("R01", inv, new KnowledgeState(world), out _));
            Assert.AreEqual(0, inv.Available(new ItemId("CRA01"), CraftQuality.Fine));
        }

        [Test]
        public void Weld_PassesAtNinetyPercent_AndRestoresFromMask()
        {
            var w = new WeldTrack(20);
            Assert.IsTrue(w.Weld(0)); Assert.IsFalse(w.Weld(0)); Assert.IsFalse(w.Weld(20));
            Assert.AreEqual(5, w.CoveragePercent);
            var r = new WeldTrack(20, w.Mask);
            for (int i = 1; i < 17; i++) r.Weld(i);
            Assert.AreEqual(85, r.CoveragePercent); Assert.IsFalse(r.Passed);
            r.Weld(17);
            Assert.AreEqual(90, r.CoveragePercent); Assert.IsTrue(r.Passed);
            r.Weld(18);
            Assert.AreEqual(95, r.CoveragePercent); Assert.IsFalse(r.Full);
            r.Weld(19);
            Assert.IsTrue(r.Full);
        }

        [Test]
        public void Oil_FillWindowIs80To100Percent_AndSpillsAbove()
        {
            Assert.IsFalse(LubeRules.Filled(0.79f)); Assert.IsTrue(LubeRules.Filled(0.8f)); Assert.IsTrue(LubeRules.Filled(1f));
            Assert.IsTrue(LubeRules.Spills(1.01f)); Assert.IsFalse(LubeRules.Filled(1.01f));
        }

        [Test]
        public void Voltage_SaysLowOrHigh()
        {
            Assert.AreEqual("ĐIỆN ÁP THẤP", ControlRules.VoltageError(44, false)); Assert.AreEqual("ĐIỆN ÁP CAO", ControlRules.VoltageError(56, false));
            Assert.IsEmpty(ControlRules.VoltageError(45, false)); Assert.IsEmpty(ControlRules.VoltageError(55, false));
        }

        [Test]
        public void Lube_ThreeMovingPartsOnly_AndSlotsNeverCollide()
        {
            for (int seed = -7; seed < 40; seed++)
            {
                bool cw = LubeRules.Clockwise(seed);
                Assert.IsFalse(cw, "Luôn quay ngược chiều kim");
                Assert.AreEqual(LubeRules.Result.Ok, LubeRules.Evaluate(LubeRules.CorrectMask, cw, seed));
                Assert.AreEqual(LubeRules.Result.WrongDirection, LubeRules.Evaluate(LubeRules.CorrectMask, !cw, seed));
                Assert.AreEqual(LubeRules.Result.Jammed, LubeRules.Evaluate(0b11111, cw, seed));   // tra hết không được
                int used = 0;
                for (int p = 0; p < LubeRules.PointCount; p++) used |= 1 << LubeRules.Slot(seed, p);
                Assert.AreEqual(0b11111, used);
            }
        }
    }
}
