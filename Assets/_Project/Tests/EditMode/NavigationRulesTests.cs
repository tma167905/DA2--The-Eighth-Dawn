using NUnit.Framework;
using SevenDays.Core;

namespace SevenDays.Tests.EditMode
{
    public class NavigationRulesTests
    {
        [Test]
        public void SensorAndFocus_FollowGdd()
        {
            Assert.IsTrue(NavigationRules.SensorCompatible(50, 'N'));
            Assert.IsFalse(NavigationRules.SensorCompatible(75, 'N'));
            Assert.IsFalse(NavigationRules.SensorCompatible(50, 'M'));
            Assert.IsTrue(NavigationRules.Focused(55, 50, false));
            Assert.IsFalse(NavigationRules.Focused(56, 50, false));
            Assert.IsTrue(NavigationRules.Focused(60, 50, true));
        }

        [Test]
        public void Targets_AreReachableAndNotSolvedAtStart([Values(-2147483647, -97, 0, 1, 12345, 2147483647)] int seed)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                int t = NavigationRules.AimTarget(seed, axis);
                Assert.That(t, Is.InRange(30, 70));
                Assert.Greater(System.Math.Abs(NavigationRules.AimStart(t) - t), 10);
            }
            int f = NavigationRules.TargetFrequency(seed), p = NavigationRules.TargetPhase(seed);
            Assert.That(f, Is.InRange(NavigationRules.MinFrequency + 1, NavigationRules.MaxFrequency));
            Assert.That(p, Is.InRange(NavigationRules.PhaseStep, 360 - NavigationRules.PhaseStep));
            Assert.AreEqual(0, f % NavigationRules.FrequencyStep);
            Assert.AreEqual(0, p % NavigationRules.PhaseStep);
        }
    }
}
