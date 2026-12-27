namespace SevenDays.Core
{
    public enum EndingId { None = 0, LeftBehind, Stranded, AloneHome, TogetherHome }

    public enum LaunchStatus { Locked, Gamble, Safe }

    /// <summary>Điều kiện khởi động và bốn kết thúc (GDD v3.4 §9.4–9.5). Thuần hàm, không giữ trạng thái.</summary>
    public static class EndingRules
    {
        const string CoreInstall = "R07", CoreTune = "R08";
        public const int GamblePermille = 725;   // T = 93,75 % → 72,5 %

        /// <summary>Mã dữ liệu của kết thúc trong StoryCatalog.</summary>
        public static string Code(EndingId id)
        {
            switch (id)
            {
                case EndingId.LeftBehind: return "SE";
                case EndingId.Stranded: return "BE";
                case EndingId.AloneHome: return "NE";
                case EndingId.TogetherHome: return "GE";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Rời căn cứ lúc này thì Nolan có đi mất không. Đồng hồ còn trên bàn thì chưa tính, vì người chơi chưa có cách nào cầm lại.
        /// </summary>
        public static bool LeavesWatchBehind(MachineState machine, WatchTracker watch)
            => machine.IsCompleted(CoreInstall) && !watch.TrapDone
               && (watch.Location == WatchLocation.NolanHas || watch.Location == WatchLocation.InSlot);

        /// <summary>An toàn khi xong mọi việc; đánh cược khi chỉ còn thiếu R08. Chưa qua đối chất không phải lý do khóa.</summary>
        public static LaunchStatus Launch(MachineState machine, WatchTracker watch, out string reason)
        {
            reason = string.Empty;
            if (!machine.IsCompleted(CoreInstall)) { reason = "Cần lắp lõi năng lượng trước."; return LaunchStatus.Locked; }
            int missing = 0;
            bool coreTuned = true;
            foreach (var t in machine.Tasks)
            {
                if (machine.IsCompleted(t.id)) continue;
                if (t.id == CoreTune) coreTuned = false; else missing++;
            }
            if (missing > 0) { reason = $"Còn {missing} việc sửa chưa xong."; return LaunchStatus.Locked; }
            if (watch.Location == WatchLocation.NolanHas || watch.Location == WatchLocation.OnTable)
            { reason = "Khe định vị trống: cần đồng hồ."; return LaunchStatus.Locked; }
            return coreTuned ? LaunchStatus.Safe : LaunchStatus.Gamble;
        }

        /// <summary>Kết quả cược cố định theo seed của lượt chơi, nên nạp lại save không đổi được vận may.</summary>
        public static bool GambleSucceeds(int seed) => SeededPlacement.Choose(seed, "Launch_Gamble", 1000) < GamblePermille;

        public static EndingId Resolve(LaunchStatus status, bool gambleSucceeds, bool withNolan, bool truthKnown)
        {
            if (status == LaunchStatus.Locked) return EndingId.None;
            if (status == LaunchStatus.Gamble && !gambleSucceeds) return EndingId.Stranded;
            return withNolan && truthKnown ? EndingId.TogetherHome : EndingId.AloneHome;
        }
    }
}
