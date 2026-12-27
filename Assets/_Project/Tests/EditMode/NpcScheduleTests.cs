using NUnit.Framework;
using SevenDays.Core;

namespace SevenDays.Tests.EditMode
{
    public class NpcScheduleTests
    {
        [TestCase(DayPhase.DayOpening, false)]
        [TestCase(DayPhase.Day, false)]
        [TestCase(DayPhase.Night, true)]
        [TestCase(DayPhase.DayEnd, true)]
        [TestCase(DayPhase.Expired, true)]
        public void NightPoint_FollowsPhase(DayPhase phase, bool expected) => Assert.AreEqual(expected, NpcSchedule.IsNightPoint(phase));

        [Test]
        public void Busy_BeginEnd()
        {
            var b = new NpcBusyState();
            Assert.IsFalse(b.IsBusy("NPC01"));
            b.Begin("NPC01");
            Assert.IsTrue(b.IsBusy("NPC01"));
            b.End("NPC01");
            Assert.IsFalse(b.IsBusy("NPC01"));
        }
    }
}
