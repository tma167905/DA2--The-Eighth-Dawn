using System.Reflection;
using NUnit.Framework;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Tests.EditMode
{
    public class DefinitionRegistryTests
    {
        sealed class TestDef : Definition { }

        static TestDef Make(string id)
        {
            var d = ScriptableObject.CreateInstance<TestDef>();
            typeof(Definition).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(d, id);
            return d;
        }

        [Test]
        public void Load_RegistersValid_AndReportsDuplicatesAndEmpty()
        {
            var reg = new DefinitionRegistry<TestDef>();
            var a = Make("A01"); var b = Make("A02"); var dup = Make("A01"); var empty = Make("");
            var errors = reg.Load(new[] { a, b, dup, empty, null });
            Assert.AreEqual(2, reg.Count);
            Assert.AreEqual(3, errors.Count);
            Assert.AreSame(a, reg.Get("A01"));
            Assert.IsFalse(reg.TryGet("A03", out _));
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => reg.Get("A03"));
            foreach (var d in new[] { a, b, dup, empty }) Object.DestroyImmediate(d);
        }

        [Test]
        public void AreaDefinition_ExposesTypedAreaId()
        {
            var area = ScriptableObject.CreateInstance<AreaDefinition>();
            typeof(Definition).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(area, "A01");
            Assert.AreEqual(new AreaId("A01"), area.AreaId);
            Object.DestroyImmediate(area);
        }
    }
}
