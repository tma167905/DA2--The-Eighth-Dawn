using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Repair;
using UnityEditor;

namespace SevenDays.Tests.EditMode
{
    public class MachineStagesTests
    {
        [Test]
        public void CompletionAndReloadFollowEachModule()
        {
            var tasks = AssetDatabase.LoadAssetAtPath<RepairCatalog>("Assets/_Project/Data/Repair/RepairCatalog.asset").Tasks;
            var data = new MachineState(new WorldState(),tasks);
            Assert.AreEqual(0,MachineStages.Stage(data));
            foreach (var id in new[]{"R05","R17","R03","R02","R01","R18","R19"}) data.ForceComplete(id);
            Assert.AreEqual(0,MachineStages.Stage(data));
            data.ForceComplete("R20");
            Assert.AreEqual(2,MachineStages.Stage(data));
            var early=data.Snapshot();
            data.ForceComplete("R04");
            Assert.AreEqual(3,MachineStages.Stage(data));
            data.ForceComplete("R06");
            data.ForceComplete("R07");
            Assert.AreEqual(3,MachineStages.Stage(data));
            data.ForceComplete("R08");
            Assert.AreEqual(7,MachineStages.Stage(data));
            Assert.AreEqual(10000,data.ProgressUnits());
            var done=data.Snapshot();
            data.Restore(early);
            Assert.AreEqual(2,MachineStages.Stage(data));
            data.Restore(done);
            Assert.AreEqual(7,MachineStages.Stage(data));
        }

        [Test]
        public void OldSaveBehindParts_MovesToFrontOfDeck()
        {
            var moved = MachineStages.OutOfMachine(new UnityEngine.Vector3(2f, .25f, 4f));
            Assert.Less(moved.z, 1.75f);
            var outside = new UnityEngine.Vector3(4f, 0f, 4f);
            Assert.AreEqual(outside, MachineStages.OutOfMachine(outside));
        }
    }
}