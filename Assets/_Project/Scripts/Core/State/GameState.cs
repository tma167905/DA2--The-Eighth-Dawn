namespace SevenDays.Core
{
    /// <summary>
    /// Trạng thái toàn cục. Thứ tự ưu tiên khi chồng lớp (GDD §11.4):
    /// Ending > pause/đọc/thoại/cutscene/nạp map > gameplay.
    /// </summary>
    public enum GameState
    {
        Boot = 0,
        Playing,      // khám phá: đồng hồ 1×
        Repair,       // sửa chữa/gia công/chạy thử: đồng hồ 1×
        Activation,   // bảng khởi động: 1× (dừng ngay khi xác nhận → Resolving)
        Paused,       // Esc: 0×
        Reading,      // đọc sách/manual, túi đồ, đồng hồ (xem): 0×
        Dialogue,     // hội thoại: 0×
        Cutscene,     // hoạt cảnh/kết ngày/mở ngày: 0×
        Loading,      // nạp map qua cổng: 0×
        Resolving,    // đang xử lý kết quả cược: 0×
        Ended,        // đã có ending
    }
}
