namespace SevenDays.Core
{
    /// <summary>
    /// Số ngày hiển thị và số đo tín hiệu (GDD v3.4 §2.3). Số ngày do Nolan chỉnh nên luôn đếm từ 7; tín hiệu do máy tự đo nên luôn đúng.
    /// Cỗ máy giữ đường về đúng 7 ngày; lượt chơi chỉ là những ngày cuối của quãng đó.
    /// </summary>
    public static class SignalRules
    {
        public const int MachineDays = 7;

        /// <summary>Ngày thật tính từ lúc tới nơi (ngày chơi 1 của lượt 3 ngày là ngày thật 5).</summary>
        public static int RealDay(int day, int totalDays) => System.Math.Min(MachineDays, MachineDays - totalDays + day);

        /// <summary>Tín hiệu còn lại, 0–1: mỗi ngày mất một phần bảy, giảm dần theo giờ đồng hồ.</summary>
        public static float Signal(int day, float dayElapsed01, int totalDays)
        {
            float left = totalDays - day + 1 - System.Math.Max(0f, System.Math.Min(1f, dayElapsed01));
            return System.Math.Max(0f, left) / MachineDays;
        }

        public static int SignalPercent(TimeManager t)
            => (int)System.Math.Round(100f * Signal(t.Day, DayElapsed(t), TimeManager.TotalDays), System.MidpointRounding.AwayFromZero);

        /// <summary>Phần của ngày hiện tại đã trôi qua, 0–1.</summary>
        public static float DayElapsed(TimeManager t)
        {
            switch (t.Phase)
            {
                case DayPhase.DayOpening: return 0f;
                case DayPhase.Day: return (t.Pace.DaySeconds - t.PhaseRemaining) / t.Pace.DayLength;
                case DayPhase.Night: return (t.Pace.DayLength - t.PhaseRemaining) / t.Pace.DayLength;
                default: return 1f;
            }
        }

        /// <summary>Dòng "Còn … ngày". Trước khi biết sự thật là số Nolan đã chỉnh, sau đó là số thật.</summary>
        public static string DaysLeft(int day, int totalDays, bool truthKnown)
        {
            int left = truthKnown ? totalDays - day + 1 : MachineDays - day + 1;
            return truthKnown && left <= 1 ? "Đêm nay" : $"Còn {System.Math.Max(1, left)} ngày";
        }

        static readonly string[] Names = { "đầu tiên", "thứ hai", "thứ ba", "thứ tư", "thứ năm", "thứ sáu", "thứ bảy" };

        public static string DayName(int day) => "Ngày " + Names[System.Math.Max(1, System.Math.Min(Names.Length, day)) - 1];
    }
}
