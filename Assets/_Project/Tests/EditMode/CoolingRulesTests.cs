using System.Collections.Generic;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public class CoolingRulesTests
    {
        static List<string> Solutions(bool pumpB)
        {
            var list = new List<string>();
            for (int i = 0; i <= CoolingRules.MaxValve; i++)
                for (int o = 0; o <= CoolingRules.MaxValve; o++)
                    if (CoolingRules.InRange(CoolingRules.Level(i, o), CoolingRules.Flow(i, o), pumpB)) list.Add(i + "," + o);
            return list;
        }

        [Test]
        public void Valves_HaveTheSolutionsInGdd()
        {
            CollectionAssert.AreEqual(new[] { "2,1" }, Solutions(false));
            CollectionAssert.AreEqual(new[] { "2,0", "2,1", "3,1" }, Solutions(true));
        }

        [Test]
        public void Pump_NeedsFlowSixtyToEightyAndPortK()
        {
            Assert.IsTrue(CoolingRules.PumpCompatible(70, 'K'));
            Assert.IsFalse(CoolingRules.PumpCompatible(90, 'K'));
            Assert.IsFalse(CoolingRules.PumpCompatible(70, 'L'));
        }

        [Test]
        public void StartingTools_AreNotRequiredInInventory()
        {
            var world = new WorldState();
            var machine = new MachineState(world, new[]
            {
                new RepairTaskEntry { id = "R13", module = "M04", weightUnits = 250, prerequisites = new string[0], books = new string[0],
                    items = new[] { new RepairRequirement { item = "TOOL06", variant = "", amount = 1, consumed = false } } },
            });
            machine.Begin("R13");
            Assert.IsTrue(machine.TryComplete("R13", new Inventory(), new KnowledgeState(world), out var miss), string.Join("; ", miss));
        }
    }
}
