using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>
    /// Quy tắc cổng dịch chuyển (GDD §3.1). Trạng thái "đang mở/khóa" luôn TÍNH LẠI từ cờ trong WorldState
    /// (không lưu cờ dẫn xuất); đích đã mở giữ vĩnh viễn vì cờ mở không bị gỡ.
    /// </summary>
    public static class PortalRules
    {
        /// <summary>Cổng đặt trong khu <paramref name="from"/> có dùng được không (BASE: sau khi xong R05).</summary>
        public static bool CanDepartFrom(AreaDefinition from, WorldState world, out string reason)
        {
            reason = string.Empty;
            if (from == null) return true;
            if (world.AllSet(from.DepartureFlags)) return true;
            reason = string.IsNullOrEmpty(from.DepartureLockedReason) ? "Cổng chưa hoạt động." : from.DepartureLockedReason;
            return false;
        }

        /// <summary>Đích <paramref name="to"/> đã mở chưa (A01 có sẵn; A02/A03 theo cờ mở khóa).</summary>
        public static bool IsDestinationOpen(AreaDefinition to, WorldState world, out string reason)
        {
            reason = string.Empty;
            if (to == null) return false;
            if (world.AllSet(to.OpenFlags)) return true;
            reason = string.IsNullOrEmpty(to.LockedReason) ? "Chưa mở được." : to.LockedReason;
            return false;
        }
    }
}
