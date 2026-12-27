using System.Collections.Generic;
using NUnit.Framework;
using SevenDays.Core;

namespace SevenDays.Tests.EditMode
{
    public class SeededPlacementTests
    {
        static readonly string[] Groups = { "A01_MAT01", "A01_MAT02", "A02_COM03", "A03_EnergyStone", "A03_MAT05", "A03_ResonanceSensor" };

        [Test]
        public void ManySeeds_AlwaysInRange_AndEveryCandidateReachable()
        {
            foreach (int count in new[] { 2, 3 })
            {
                var seen = new HashSet<int>();
                for (int seed = 1; seed <= 5000; seed++)
                    foreach (var g in Groups)
                    {
                        int i = SeededPlacement.Choose(seed, g, count);
                        Assert.That(i, Is.InRange(0, count - 1));
                        seen.Add(i);
                    }
                Assert.AreEqual(count, seen.Count, "mọi ứng viên phải có thể được chọn");
            }
        }

        [Test]
        public void SameSeed_SameResult_RegardlessOfCallOrder()
        {
            int a1 = SeededPlacement.Choose(1234, "A01_MAT01", 3);
            int b1 = SeededPlacement.Choose(1234, "A02_COM03", 3);
            int b2 = SeededPlacement.Choose(1234, "A02_COM03", 3);
            int a2 = SeededPlacement.Choose(1234, "A01_MAT01", 3);
            Assert.AreEqual(a1, a2);
            Assert.AreEqual(b1, b2);
        }

        [Test]
        public void DifferentSeeds_GiveVariety()
        {
            var seen = new HashSet<int>();
            for (int s = 0; s < 200; s++) seen.Add(SeededPlacement.Choose(s, "A01_MAT01", 3));
            Assert.AreEqual(3, seen.Count);
        }

        [Test]
        public void Distribution_RoughlyUniform()
        {
            var c = new int[3];
            for (int s = 0; s < 6000; s++) c[SeededPlacement.Choose(s, "G", 3)]++;
            foreach (var n in c) Assert.That(n, Is.InRange(1600, 2400));
        }

        [Test]
        public void EdgeCases() 
        {
            Assert.AreEqual(-1, SeededPlacement.Choose(1, "x", 0));
            Assert.AreEqual(0, SeededPlacement.Choose(1, "x", 1));
        }

        [Test]
        public void Seed_Restore_KeepsValue()
        {
            var s = PlacementSeed.NewRandom();
            int v = s.Value;
            var t = new PlacementSeed(0);
            t.Restore(v);
            Assert.AreEqual(v, t.Value);
        }
    }
}
