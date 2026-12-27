using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using UnityEditor;
using UnityEngine;

namespace SevenDays.Tests.EditMode
{
    public class AudioTests
    {
        static RepairCatalog Cat() => AssetDatabase.LoadAssetAtPath<RepairCatalog>("Assets/_Project/Data/Repair/RepairCatalog.asset");

        [Test]
        public void ModuleMotif_OnlyWhenAllTasksOfModuleDone()
        {
            var m = new MachineState(new WorldState(), Cat().Tasks);
            m.ForceComplete("R01"); m.ForceComplete("R02"); m.ForceComplete("R03");
            Assert.IsNull(AudioRules.ModuleCompletedBy(m, "R03"));
            m.ForceComplete("R04");
            Assert.AreEqual("M01", AudioRules.ModuleCompletedBy(m, "R04"));
            Assert.IsNull(AudioRules.ModuleCompletedBy(m, "R99"));
        }

        [Test]
        public void Catalog_EmptyEntries_AreSilentNotErrors()
        {
            var c = ScriptableObject.CreateInstance<AudioCatalog>();
            c.cues = new[] { new CueEntry { cue = SoundCue.Pickup, clips = new AudioClip[0] } };
            Assert.IsFalse(c.TryGetCue(SoundCue.Pickup, out _));
            Assert.IsFalse(c.TryGetArea("A01", out _));
            Assert.IsNull(c.Motif("M01"));
            Object.DestroyImmediate(c);
        }
    }
}
