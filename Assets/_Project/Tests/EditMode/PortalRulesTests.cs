using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Tests.EditMode
{
    public class PortalRulesTests
    {
        static AreaDefinition Make(string[] open, string reason)
        {
            var d = ScriptableObject.CreateInstance<AreaDefinition>();
            var so = new UnityEditor.SerializedObject(d);
            var arr = so.FindProperty("openFlags");
            arr.arraySize = open.Length;
            for (int i = 0; i < open.Length; i++) arr.GetArrayElementAtIndex(i).FindPropertyRelative("value").stringValue = open[i];
            so.FindProperty("lockedReason").stringValue = reason;
            so.ApplyModifiedPropertiesWithoutUndo();
            return d;
        }

        [Test]
        public void NoFlags_DestinationIsOpen()
        {
            Assert.IsTrue(PortalRules.IsDestinationOpen(Make(new string[0], ""), new WorldState(), out _));
        }

        [Test]
        public void FlagRequired_LockedWithReason_ThenOpenAndStaysOpen()
        {
            var w = new WorldState();
            var d = Make(new[] { "A03Unlocked" }, "Cần CL05 và Q08");
            Assert.IsFalse(PortalRules.IsDestinationOpen(d, w, out var why));
            Assert.AreEqual("Cần CL05 và Q08", why);
            w.Set(new FlagId("A03Unlocked"));
            Assert.IsTrue(PortalRules.IsDestinationOpen(d, w, out _));
            Assert.IsTrue(PortalRules.IsDestinationOpen(d, w, out _)); // dẫn xuất từ cờ gốc, giữ vĩnh viễn
        }

        [Test]
        public void NullDestination_NotOpen() => Assert.IsFalse(PortalRules.IsDestinationOpen(null, new WorldState(), out _));
    }
}
