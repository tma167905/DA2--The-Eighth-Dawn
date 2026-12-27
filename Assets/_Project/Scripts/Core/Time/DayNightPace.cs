namespace SevenDays.Core
{
    /// <summary>
    /// Nhịp ngày/đêm (GDD §2.5): thời lượng sáng/tối tính bằng GIÂY đồng hồ hoạt động.
    /// Tiêu chuẩn 8/4 phút (mặc định, GDD v3.4 §2.3), Thư thả 10/5, Khám phá 15/7, Tùy chỉnh 5–20 / 3–10 (bước 1 phút).
    /// Không ảnh hưởng T, xác suất hay ending.
    /// </summary>
    public readonly struct DayNightPace
    {
        public readonly float DaySeconds;
        public readonly float NightSeconds;

        public DayNightPace(float daySeconds, float nightSeconds) { DaySeconds = daySeconds; NightSeconds = nightSeconds; }

        public static DayNightPace Standard => new DayNightPace(8 * 60f, 4 * 60f);
        public static DayNightPace Relaxed => new DayNightPace(10 * 60f, 5 * 60f);
        public static DayNightPace Explorer => new DayNightPace(15 * 60f, 7 * 60f);

        /// <summary>Tùy chỉnh theo phút; kẹp vào khoảng GDD cho phép (5–20 / 3–10).</summary>
        public static DayNightPace Custom(int dayMinutes, int nightMinutes)
        {
            dayMinutes = dayMinutes < 5 ? 5 : (dayMinutes > 20 ? 20 : dayMinutes);
            nightMinutes = nightMinutes < 3 ? 3 : (nightMinutes > 10 ? 10 : nightMinutes);
            return new DayNightPace(dayMinutes * 60f, nightMinutes * 60f);
        }

        public float DayLength => DaySeconds + NightSeconds;
        /// <summary>Tổng cả lượt chơi (giây).</summary>
        public float TotalSeconds => DayLength * TimeManager.TotalDays;
        /// <summary>Cảnh báo khi tổng thời gian ngắn hơn nhịp tiêu chuẩn.</summary>
        public bool IsBelowRecommended => TotalSeconds < Standard.TotalSeconds - 0.01f;
    }
}
