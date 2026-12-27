using System.Collections.Generic;

namespace SevenDays.Core
{
    /// <summary>
    /// Lịch NPC 2 pha (GDD §5): điểm ban ngày / điểm ban đêm. Tính lại từ pha hiện tại, không lưu vị trí.
    /// Đêm = Night, DayEnd, Expired; còn lại là ngày.
    /// </summary>
    public static class NpcSchedule
    {
        public static bool IsNightPoint(DayPhase phase) => phase == DayPhase.Night || phase == DayPhase.DayEnd || phase == DayPhase.Expired;
    }

    /// <summary>
    /// NPC đang tương tác (thoại...). Hệ thống hội thoại (GĐ6) gọi Begin/End; lịch chỉ đổi điểm sau khi NPC rảnh.
    /// </summary>
    public sealed class NpcBusyState
    {
        readonly HashSet<string> _busy = new HashSet<string>();
        public bool IsBusy(string npcId) => _busy.Contains(npcId);
        public void Begin(string npcId) => _busy.Add(npcId);
        public void End(string npcId) => _busy.Remove(npcId);
    }
}
