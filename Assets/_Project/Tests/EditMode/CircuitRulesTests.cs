using System.Collections.Generic;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public class CircuitRulesTests
    {
        [Test]
        public void FlowBoard_HasExactlyOneSolution()
        {
            var paths = new[] { new List<int>(), new List<int>(), new List<int>() };
            var used = new HashSet<int>(FlowBoard.Blocked);
            foreach (var e in FlowBoard.Ends) used.Add(e);
            var found = new List<string>();
            Search(0, FlowBoard.Ends[0], paths, used, found);
            Assert.AreEqual(1, found.Count, string.Join(" | ", found));
        }

        static void Search(int pair, int at, List<int>[] paths, HashSet<int> used, List<string> found)
        {
            if (found.Count > 1) return;
            paths[pair].Add(at);
            int goal = FlowBoard.Ends[pair * 2 + 1];
            if (FlowBoard.Adjacent(at, goal))
            {
                paths[pair].Add(goal);
                if (pair + 1 < FlowBoard.PairCount) Search(pair + 1, FlowBoard.Ends[(pair + 1) * 2], paths, used, found);
                else { Assert.IsTrue(FlowBoard.Solved(paths)); found.Add(string.Join(".", paths[0]) + ";" + string.Join(".", paths[1]) + ";" + string.Join(".", paths[2])); }
                paths[pair].RemoveAt(paths[pair].Count - 1);
            }
            for (int n = 0; n < FlowBoard.Cells; n++)
                if (FlowBoard.Adjacent(at, n) && used.Add(n)) { Search(pair, n, paths, used, found); used.Remove(n); }
            paths[pair].RemoveAt(paths[pair].Count - 1);
        }

        [Test]
        public void Fuse_OnlyLoadFourToSixAndNotBurnt()
        {
            Assert.IsTrue(FuseRules.Compatible(5, false));
            Assert.IsFalse(FuseRules.Compatible(8, false));
            Assert.IsFalse(FuseRules.Compatible(5, true));
        }

        [Test]
        public void FineWireAndSpareFuse_AreAccepted()
        {
            var world = new WorldState();
            var tasks = new[]
            {
                Task("R09", new RepairRequirement { item = "CRA03", variant = "H", amount = 1, consumed = true }),
                Task("R12", new RepairRequirement { item = "COM01", variant = "", amount = 1, consumed = true }),
            };
            var machine = new MachineState(world, tasks);
            var inv = new Inventory();
            inv.Add(new ItemId("CRA03"), 1, "H" + CraftQuality.Fine);
            inv.Add(new ItemId("COM01"), 1, FuseRules.VariantB);
            var know = new KnowledgeState(world);
            machine.Begin("R09"); machine.Begin("R12");
            Assert.IsTrue(machine.TryComplete("R09", inv, know, out _));
            Assert.IsFalse(machine.TryComplete("R12", inv, know, out _));   // không tự lấy linh kiện thay thế
            Assert.IsTrue(machine.TryComplete("R12", inv, know, out _, FuseRules.VariantB));
            Assert.AreEqual(0, inv.Available(new ItemId("COM01"), FuseRules.VariantB));
        }

        static RepairTaskEntry Task(string id, RepairRequirement r)
            => new RepairTaskEntry { id = id, module = "M03", weightUnits = 375, prerequisites = new string[0], books = new string[0], items = new[] { r } };
    }
}
