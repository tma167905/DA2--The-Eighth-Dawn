using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>
    /// Chuyển khu vực (GDD §3.1/§4): mỗi khu một scene, nạp cộng thêm trên Persistent scene.
    /// Cổng dịch chuyển (S5.4) và Continue/Load chỉ gọi qua giao diện này.
    /// </summary>
    public interface IAreaService
    {
        AreaId Current { get; }
        bool IsTransitioning { get; }
        /// <summary>Chuyển sang khu <paramref name="area"/> tại điểm spawn (rỗng = mặc định của khu). false nếu đang chuyển/không biết khu.</summary>
        /// <summary>
        /// Chuyển sang khu <paramref name="area"/>. <paramref name="minSeconds"/>: hiệu ứng tối thiểu (cổng: 3–5 s, GDD §3.1),
        /// kéo dài thay vì hiện màn tải riêng nếu nạp chậm; không tính vào đồng hồ (lớp phủ Loading = 0×).
        /// </summary>
        bool GoTo(AreaId area, string spawnId = null, float minSeconds = 0f);
        AreaDefinition CurrentDefinition { get; }
        System.Collections.Generic.IReadOnlyList<AreaDefinition> Areas { get; }
    }

    /// <summary>Phát khi bắt đầu chuyển khu.</summary>
    public readonly struct AreaTransitionStarted
    {
        public readonly bool Portal;   // true = đi qua cổng (có hiệu ứng), false = nạp khu ban đầu/cửa thử
        public AreaTransitionStarted(bool portal) { Portal = portal; }
    }

    /// <summary>Phát sau khi chuyển khu xong (người chơi đã đứng ở điểm spawn).</summary>
    public readonly struct AreaChanged
    {
        public readonly AreaId Previous;
        public readonly AreaId Current;
        public AreaChanged(AreaId previous, AreaId current) { Previous = previous; Current = current; }
    }
}
