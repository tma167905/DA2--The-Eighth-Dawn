namespace SevenDays.Core
{
    /// <summary>
    /// Loại Anchor chuẩn (CLAUDE.md §3, GDD §9.4). Logic chỉ tìm Anchor theo (Kind, Id), không dựa vào mesh.
    /// Tên GameObject theo quy ước: &lt;Kind&gt;_&lt;Id&gt; (vd. CameraAnchor_M01, NpcDayPoint_NPC01).
    /// </summary>
    public enum AnchorKind
    {
        Spawn = 0,          // điểm xuất hiện người chơi (SpawnPoint)
        CameraAnchor,       // camera cố định (khoang M01–M06, bàn gia công/nghiên cứu)
        SnapPoint,          // vị trí gắn linh kiện khi sửa chữa
        NpcDayPoint,        // điểm đứng NPC pha ngày
        NpcNightPoint,      // điểm đứng NPC pha tối
        PickupCandidate,    // vị trí ứng viên của vật phẩm (seed chọn 1 trong 2–3)
        Waypoint,           // điểm tham chiếu đường đi/đo khoảng cách (S4.0)
        InteractPoint,      // điểm tương tác/đứng xem
    }
}
