using System;

namespace SevenDays.Core
{
    public enum DayPhase
    {
        DayOpening = 0,  // màn mở ngày: đồng hồ CHƯA chạy (GDD §2.4)
        Day,             // ban ngày (mặc định 8 phút hoạt động)
        Night,           // ban đêm (mặc định 4 phút hoạt động)
        DayEnd,          // kết ngày: đồng hồ dừng, chờ xác nhận sang ngày mới
        Expired,         // hết đêm ngày cuối / từ bỏ → kết thúc BE (StoryDirector xử lý)
    }

    public enum RestOutcome
    {
        NotAllowed,              // không ở Day/Night
        ToNight,                 // nhảy tới lúc trời tối
        ToNextMorning,           // nhảy tới kết ngày → sáng hôm sau
        NeedsFinalConfirmation,  // đêm cuối: cần hộp cảnh báo, rồi gọi ConfirmFinalRest()
    }

    /// <summary>Trạng thái gốc của đồng hồ (để lưu/nạp; ánh xạ sang DTO ở S5.7).</summary>
    public struct TimeSnapshot
    {
        public int Day;
        public DayPhase Phase;
        public float PhaseRemaining;
        public float PaceDaySeconds, PaceNightSeconds;
        public bool HasPending;
        public float PendingDaySeconds, PendingNightSeconds;
        public float ActiveSeconds, SkippedSeconds;
        public bool WarnedFired;
    }

    /// <summary>
    /// Nguồn thời gian DUY NHẤT (GDD §2.3, §11.4). Thuần C#, không dùng Time.deltaTime: người gọi đưa dt và cờ
    /// "đồng hồ đang chạy" (1×/0×). Mẻ nền/gợi ý... đăng ký sự kiện <see cref="Advanced"/> thay vì tự đếm giờ.
    /// Trạng thái dẫn xuất (đang tối? còn bao lâu?) tính lại từ (Day, Phase, PhaseRemaining), không cộng dồn cờ.
    /// </summary>
    public sealed class TimeManager
    {
        public const int TotalDays = 3;
        public const float WarnBeforeNightSeconds = 60f;   // HUD báo trước 60 s khi sắp tối
        public const float WarnBeforeDawnSeconds = 30f;    // 30 s khi sắp sáng

        DayNightPace _pace;
        DayNightPace? _pending;
        bool _warned;

        public TimeManager(DayNightPace? pace = null)
        {
            _pace = pace ?? DayNightPace.Standard;
            Day = 1;
            Phase = DayPhase.DayOpening;
            PhaseRemaining = 0f;
        }

        public int Day { get; private set; }
        public DayPhase Phase { get; private set; }
        public float PhaseRemaining { get; private set; }
        public DayNightPace Pace => _pace;
        public bool HasPendingPace => _pending.HasValue;
        /// <summary>Tổng giây ĐỒNG HỒ CHẠY (không tính phần nghỉ bỏ qua).</summary>
        public float ActiveSeconds { get; private set; }
        /// <summary>Tổng giây bị bỏ qua do nghỉ.</summary>
        public float SkippedSeconds { get; private set; }

        public bool IsRunningPhase => Phase == DayPhase.Day || Phase == DayPhase.Night;
        public bool IsNight => Phase == DayPhase.Night;
        public bool IsEnded => Phase == DayPhase.Expired;

        /// <summary>(trước, sau). Chỉ bắn khi Phase đổi. Ngày mới = sang DayOpening với Day tăng.</summary>
        public event Action<DayPhase, DayPhase> PhaseChanged;
        /// <summary>(giây đã trôi, là phần nghỉ bỏ qua?). Mẻ nền/hàng chờ nghe sự kiện này (11.5.C).</summary>
        public event Action<float, bool> Advanced;
        /// <summary>(pha sắp tới, số giây còn lại) — bắn một lần: 60 s trước tối, 30 s trước sáng.</summary>
        public event Action<DayPhase, float> Warning;

        // ---------- vòng đời ngày ----------

        /// <summary>Kết thúc màn mở ngày → bắt đầu ban ngày, đồng hồ chạy.</summary>
        public bool ConfirmDayOpening()
        {
            if (Phase != DayPhase.DayOpening) return false;
            Enter(DayPhase.Day, _pace.DaySeconds);
            return true;
        }

        /// <summary>Sau màn kết ngày → sang ngày kế tiếp (màn mở ngày). Không dùng cho ngày cuối (đã Expired).</summary>
        public bool AcknowledgeDayEnd()
        {
            if (Phase != DayPhase.DayEnd) return false;
            Day++;
            ApplyPendingPace();
            Enter(DayPhase.DayOpening, 0f);
            return true;
        }

        /// <summary>Tiến đồng hồ. dt = giây thực; clockRunning = trạng thái game đang 1× (không phải 0×).</summary>
        public void Tick(float dt, bool clockRunning)
        {
            if (!clockRunning || dt <= 0f || !IsRunningPhase) return;
            float left = dt;
            while (left > 0f && IsRunningPhase)
            {
                float step = left < PhaseRemaining ? left : PhaseRemaining;
                PhaseRemaining -= step;
                left -= step;
                ActiveSeconds += step;
                if (step > 0f) Advanced?.Invoke(step, false);
                CheckWarning();
                if (PhaseRemaining <= 0.0001f) EndPhase();
            }
        }

        void EndPhase()
        {
            if (Phase == DayPhase.Day) Enter(DayPhase.Night, _pace.NightSeconds);
            else if (Phase == DayPhase.Night) Enter(Day < TotalDays ? DayPhase.DayEnd : DayPhase.Expired, 0f);
        }

        // ---------- nghỉ ngơi (GDD §2.3 "Nghỉ ở căn cứ hoặc cạnh cổng") ----------

        /// <summary>
        /// Nghỉ: bỏ phần thời gian còn lại tới pha kế. Phần bỏ qua được báo qua <see cref="Advanced"/> (isRest=true) để mẻ nền chỉ tiến đúng số giây đó.
        /// Đêm cuối trả NeedsFinalConfirmation (hộp cảnh báo; đồng ý → <see cref="ConfirmFinalRest"/>).
        /// </summary>
        public RestOutcome Rest()
        {
            if (!IsRunningPhase) return RestOutcome.NotAllowed;
            if (Phase == DayPhase.Night && Day == TotalDays) return RestOutcome.NeedsFinalConfirmation;

            float skipped = PhaseRemaining;
            SkippedSeconds += skipped;
            PhaseRemaining = 0f;
            var outcome = Phase == DayPhase.Day ? RestOutcome.ToNight : RestOutcome.ToNextMorning;
            if (skipped > 0f) Advanced?.Invoke(skipped, true);
            EndPhase();
            return outcome;
        }

        /// <summary>Đêm cuối: người chơi đồng ý "Từ bỏ hành trình" → hết giờ (Ending 02).</summary>
        public bool ConfirmFinalRest()
        {
            if (Phase != DayPhase.Night || Day != TotalDays) return false;
            SkippedSeconds += PhaseRemaining;
            float skipped = PhaseRemaining;
            PhaseRemaining = 0f;
            if (skipped > 0f) Advanced?.Invoke(skipped, true);
            Enter(DayPhase.Expired, 0f);
            return true;
        }

        // ---------- nhịp ----------

        /// <summary>Đổi nhịp: có hiệu lực từ ngày kế tiếp (GDD §2.5); riêng trước khi bắt đầu ngày 1 thì áp ngay.</summary>
        public void SetPace(DayNightPace pace)
        {
            if (Day == 1 && Phase == DayPhase.DayOpening) { _pace = pace; _pending = null; }
            else _pending = pace;
        }

        void ApplyPendingPace()
        {
            if (!_pending.HasValue) return;
            _pace = _pending.Value;
            _pending = null;
        }

        // ---------- lưu / nạp ----------

        public TimeSnapshot Snapshot() => new TimeSnapshot
        {
            Day = Day, Phase = Phase, PhaseRemaining = PhaseRemaining,
            PaceDaySeconds = _pace.DaySeconds, PaceNightSeconds = _pace.NightSeconds,
            HasPending = _pending.HasValue,
            PendingDaySeconds = _pending.HasValue ? _pending.Value.DaySeconds : 0f,
            PendingNightSeconds = _pending.HasValue ? _pending.Value.NightSeconds : 0f,
            ActiveSeconds = ActiveSeconds, SkippedSeconds = SkippedSeconds, WarnedFired = _warned,
        };

        /// <summary>Nạp trạng thái gốc; không bắn sự kiện (hệ thống phụ thuộc tự làm mới).</summary>
        public void Restore(TimeSnapshot s)
        {
            Day = Math.Max(1, Math.Min(TotalDays, s.Day));
            Phase = s.Phase;
            PhaseRemaining = Math.Max(0f, s.PhaseRemaining);
            _pace = new DayNightPace(s.PaceDaySeconds, s.PaceNightSeconds);
            _pending = s.HasPending ? new DayNightPace(s.PendingDaySeconds, s.PendingNightSeconds) : (DayNightPace?)null;
            ActiveSeconds = s.ActiveSeconds;
            SkippedSeconds = s.SkippedSeconds;
            _warned = s.WarnedFired;
        }

        // ---------- nội bộ ----------

        void Enter(DayPhase next, float remaining)
        {
            var prev = Phase;
            Phase = next;
            PhaseRemaining = remaining;
            _warned = false;
            PhaseChanged?.Invoke(prev, next);
        }

        void CheckWarning()
        {
            if (_warned) return;
            if (Phase == DayPhase.Day && PhaseRemaining <= WarnBeforeNightSeconds && PhaseRemaining > 0f)
            { _warned = true; Warning?.Invoke(DayPhase.Night, PhaseRemaining); }
            else if (Phase == DayPhase.Night && Day < TotalDays && PhaseRemaining <= WarnBeforeDawnSeconds && PhaseRemaining > 0f)
            { _warned = true; Warning?.Invoke(DayPhase.DayOpening, PhaseRemaining); }
        }
    }
}
