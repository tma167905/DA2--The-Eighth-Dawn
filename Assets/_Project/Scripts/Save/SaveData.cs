using System;
using System.Collections.Generic;

namespace SevenDays.Save
{
    /// <summary>
    /// DTO lưu game (tách khỏi dữ liệu thiết kế và trạng thái runtime — CLAUDE.md §2). Có phiên bản để di trú sau này.
    /// Chỉ chứa trạng thái GỐC (ngày/pha/giây, cờ, seed, vị trí); trạng thái dẫn xuất tính lại khi nạp (GDD §11.5.B).
    /// S5.7 tối thiểu: chưa có túi đồ/mẻ nền/việc sửa (GĐ6 thêm trường, tăng Version nếu cần).
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 3;   // v3: thêm việc sửa (S6.6); v1/v2 vẫn đọc được (túi/việc trống)

        public int Version = CurrentVersion;
        public string SavedAtUtc = string.Empty;

        // Thời gian (TimeManager)
        public int Day = 1;
        public int Phase;                       // DayPhase (int, ổn định theo thứ tự enum)
        public float PhaseRemaining;
        public float PaceDaySeconds, PaceNightSeconds;
        public bool HasPendingPace;
        public float PendingDaySeconds, PendingNightSeconds;
        public float ActiveSeconds, SkippedSeconds;
        public bool WarnedFired;

        // Thế giới
        public List<string> Flags = new List<string>();
        public int PlacementSeed;

        // Túi đồ (S6.1)
        public List<InventoryEntryDto> Inventory = new List<InventoryEntryDto>();

        // Việc sửa chữa (S6.6)
        public List<RepairTaskDto> Repair = new List<RepairTaskDto>();

        // Vị trí
        public string AreaId = string.Empty;
        public float PlayerX, PlayerY, PlayerZ, PlayerYaw;

        // Kết thúc đã xảy ra (EndingId, 0 = lượt còn đang chơi). Bản lưu cũ không có trường này nên đọc thành 0.
        public int Ending;
    }
}
