using NUnit.Framework;
using SevenDays.Core;

namespace SevenDays.Tests.EditMode
{
    public class TimeManagerTests
    {
        static TimeManager Started(DayNightPace? pace = null)
        {
            var t = new TimeManager(pace);
            Assert.IsTrue(t.ConfirmDayOpening());
            return t;
        }

        [Test]
        public void NewGame_StartsInDayOpening_ClockNotRunning()
        {
            var t = new TimeManager();
            Assert.AreEqual(DayPhase.DayOpening, t.Phase);
            t.Tick(100f, true);
            Assert.AreEqual(0f, t.ActiveSeconds);
        }

        [Test]
        public void Standard_DayIs300_NightIs120_Seconds()
        {
            var t = Started();
            Assert.AreEqual(DayPhase.Day, t.Phase);
            Assert.AreEqual(300f, t.PhaseRemaining, 0.01f);
            t.Tick(300f, true);
            Assert.AreEqual(DayPhase.Night, t.Phase);
            Assert.AreEqual(120f, t.PhaseRemaining, 0.01f);
        }

        [Test]
        public void ClockStopped_DoesNotAdvance()
        {
            var t = Started();
            t.Tick(50f, false);
            Assert.AreEqual(300f, t.PhaseRemaining, 0.01f);
            Assert.AreEqual(0f, t.ActiveSeconds);
        }

        [Test]
        public void LargeDt_CarriesAcrossPhases()
        {
            var t = Started();
            t.Tick(300f + 100f, true);
            Assert.AreEqual(DayPhase.Night, t.Phase);
            Assert.AreEqual(20f, t.PhaseRemaining, 0.01f);
            Assert.AreEqual(400f, t.ActiveSeconds, 0.01f);
        }

        [Test]
        public void NightEnd_BeforeLastDay_GoesToDayEnd_ThenNextOpening()
        {
            var t = Started();
            t.Tick(420f, true);
            Assert.AreEqual(DayPhase.DayEnd, t.Phase);
            Assert.AreEqual(1, t.Day);
            t.Tick(100f, true); // đồng hồ dừng ở kết ngày
            Assert.AreEqual(420f, t.ActiveSeconds, 0.01f);
            Assert.IsTrue(t.AcknowledgeDayEnd());
            Assert.AreEqual(2, t.Day);
            Assert.AreEqual(DayPhase.DayOpening, t.Phase);
        }

        [Test]
        public void FullRun_ThreeDays_ExpiresAfter21ActiveMinutes()
        {
            var t = Started();
            int guard = 0;
            while (!t.IsEnded && guard++ < 100)
            {
                t.Tick(420f, true);
                if (t.Phase == DayPhase.DayEnd) { t.AcknowledgeDayEnd(); t.ConfirmDayOpening(); }
            }
            Assert.AreEqual(DayPhase.Expired, t.Phase);
            Assert.AreEqual(3, t.Day);
            Assert.AreEqual(21f * 60f, t.ActiveSeconds, 0.5f);
        }

        [Test]
        public void Warning_FiresOnce_At60BeforeNight_And30BeforeDawn()
        {
            var t = Started();
            int dusk = 0, dawn = 0;
            t.Warning += (p, s) => { if (p == DayPhase.Night) dusk++; else dawn++; };
            for (int i = 0; i < 300; i++) t.Tick(1f, true);
            Assert.AreEqual(1, dusk);
            for (int i = 0; i < 120; i++) t.Tick(1f, true);
            Assert.AreEqual(1, dawn);
            Assert.AreEqual(1, dusk);
        }

        [Test]
        public void Rest_Day_JumpsToNight_ReportsSkippedSeconds()
        {
            var t = Started();
            t.Tick(100f, true);
            float adv = 0; bool restFlag = false;
            t.Advanced += (s, r) => { adv += s; restFlag = r; };
            Assert.AreEqual(RestOutcome.ToNight, t.Rest());
            Assert.AreEqual(200f, adv, 0.01f);
            Assert.IsTrue(restFlag);
            Assert.AreEqual(DayPhase.Night, t.Phase);
            Assert.AreEqual(200f, t.SkippedSeconds, 0.01f);
            Assert.AreEqual(100f, t.ActiveSeconds, 0.01f); // phần nghỉ không tính vào giờ hoạt động
        }

        [Test]
        public void Rest_Night_GoesToDayEnd()
        {
            var t = Started();
            t.Tick(300f + 30f, true);
            Assert.AreEqual(RestOutcome.ToNextMorning, t.Rest());
            Assert.AreEqual(DayPhase.DayEnd, t.Phase);
        }

        [Test]
        public void Rest_LastNight_NeedsConfirmation_ThenExpires()
        {
            var t = Started();
            for (int d = 1; d < TimeManager.TotalDays; d++) { t.Tick(420f, true); t.AcknowledgeDayEnd(); t.ConfirmDayOpening(); }
            t.Tick(300f + 10f, true);
            Assert.AreEqual(RestOutcome.NeedsFinalConfirmation, t.Rest());
            Assert.AreEqual(DayPhase.Night, t.Phase);   // chưa đổi gì khi chưa xác nhận
            Assert.IsTrue(t.ConfirmFinalRest());
            Assert.AreEqual(DayPhase.Expired, t.Phase);
        }

        [Test]
        public void Rest_NotAllowed_OutsideDayNight()
        {
            var t = new TimeManager();
            Assert.AreEqual(RestOutcome.NotAllowed, t.Rest());
        }

        [Test]
        public void SetPace_TakesEffectNextDay_ExceptBeforeDay1()
        {
            var t = new TimeManager();
            t.SetPace(DayNightPace.Relaxed);       // trước ngày 1: áp ngay
            t.ConfirmDayOpening();
            Assert.AreEqual(600f, t.PhaseRemaining, 0.01f);
            t.SetPace(DayNightPace.Explorer);      // giữa ngày: chờ ngày sau
            Assert.AreEqual(600f, t.PhaseRemaining, 0.01f);
            Assert.IsTrue(t.HasPendingPace);
            t.Tick(900f, true); t.AcknowledgeDayEnd(); t.ConfirmDayOpening();
            Assert.AreEqual(900f, t.PhaseRemaining, 0.01f);
            Assert.IsFalse(t.HasPendingPace);
        }

        [Test]
        public void Pace_Custom_ClampedAndWarned()
        {
            var p = DayNightPace.Custom(1, 99);
            Assert.AreEqual(300f, p.DaySeconds);
            Assert.AreEqual(600f, p.NightSeconds);
            Assert.IsFalse(DayNightPace.Standard.IsBelowRecommended);
            Assert.IsTrue(new DayNightPace(4 * 60f, 2 * 60f).IsBelowRecommended);
            Assert.AreEqual(21f * 60f, DayNightPace.Standard.TotalSeconds, 0.01f);
        }

        [Test]
        public void SnapshotRestore_RoundTrips()
        {
            var t = Started();
            t.Tick(123f, true);
            var snap = t.Snapshot();
            var u = new TimeManager();
            u.Restore(snap);
            Assert.AreEqual(t.Day, u.Day);
            Assert.AreEqual(t.Phase, u.Phase);
            Assert.AreEqual(t.PhaseRemaining, u.PhaseRemaining, 0.001f);
            Assert.AreEqual(t.ActiveSeconds, u.ActiveSeconds, 0.001f);
            u.Tick(10f, true);
            Assert.AreEqual(t.PhaseRemaining - 10f, u.PhaseRemaining, 0.01f);
        }
    }
}
