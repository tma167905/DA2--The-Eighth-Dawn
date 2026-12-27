using System.Collections.Generic;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public class WorldStateTests
    {
        [Test]
        public void Set_IsIdempotent_AndRaisesOnce()
        {
            var w = new WorldState();
            int n = 0;
            w.Changed += (f, v) => n++;
            Assert.IsTrue(w.Set(new FlagId("A03Discovered")));
            Assert.IsFalse(w.Set(new FlagId("A03Discovered")));
            Assert.AreEqual(1, n);
            Assert.IsTrue(w.IsSet(new FlagId("A03Discovered")));
        }

        [Test]
        public void EmptyFlag_IsIgnored()
        {
            var w = new WorldState();
            Assert.IsFalse(w.Set(default));
            Assert.IsFalse(w.IsSet(default));
            Assert.AreEqual(0, w.Count);
        }

        [Test]
        public void Clear_RemovesFlag()
        {
            var w = new WorldState();
            w.Set(new FlagId("X"));
            Assert.IsTrue(w.Clear(new FlagId("X")));
            Assert.IsFalse(w.IsSet(new FlagId("X")));
            Assert.IsFalse(w.Clear(new FlagId("X")));
        }

        [Test]
        public void AllSet_RequiresEveryFlag()
        {
            var w = new WorldState();
            w.Set(new FlagId("A"));
            Assert.IsFalse(w.AllSet(new[] { new FlagId("A"), new FlagId("B") }));
            w.Set(new FlagId("B"));
            Assert.IsTrue(w.AllSet(new[] { new FlagId("A"), new FlagId("B") }));
            Assert.IsTrue(w.AllSet(null));
        }

        [Test]
        public void SnapshotRestore_RoundTrips_SortedAndSilent()
        {
            var w = new WorldState();
            w.Set(new FlagId("B")); w.Set(new FlagId("A"));
            var snap = w.Snapshot();
            CollectionAssert.AreEqual(new[] { "A", "B" }, snap);

            var w2 = new WorldState();
            int n = 0; w2.Changed += (f, v) => n++;
            w2.Restore(snap);
            Assert.AreEqual(0, n);
            Assert.IsTrue(w2.IsSet(new FlagId("A")));
            Assert.AreEqual(2, w2.Count);
        }
    }
}
