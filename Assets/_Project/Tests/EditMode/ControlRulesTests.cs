using System.Collections.Generic;
using NUnit.Framework;
using SevenDays.Core;

namespace SevenDays.Tests.EditMode
{
    public class ControlRulesTests
    {
        [Test]
        public void LogicPanel_OnlyABDFHolds_BecauseEIsShorted()
        {
            var found = new List<int>();
            for (int m = 0; m < 1 << ControlRules.SwitchCount; m++) if (ControlRules.LogicSatisfied(m)) found.Add(m);
            CollectionAssert.AreEqual(new[] { 1 | 2 | 8 | 32 }, found);   // A, B, D, F
        }

        [Test]
        public void ChipAndKnob_FollowGdd()
        {
            Assert.IsTrue(ControlRules.ChipCompatible("C2", false));
            Assert.IsFalse(ControlRules.ChipCompatible("C1", false));
            Assert.IsFalse(ControlRules.ChipCompatible("C2", true));
            Assert.IsTrue(ControlRules.KnobWithin(55, false));
            Assert.IsFalse(ControlRules.KnobWithin(60, false));
            Assert.IsTrue(ControlRules.KnobWithin(60, true));
            Assert.IsTrue(ControlRules.SymbolsCorrect("012"));
            Assert.IsFalse(ControlRules.SymbolsCorrect("021"));
        }
    }
}
