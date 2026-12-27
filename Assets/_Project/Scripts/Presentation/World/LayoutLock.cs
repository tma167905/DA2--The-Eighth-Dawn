using UnityEngine;

namespace SevenDays.Presentation.World
{
    /// <summary>
    /// Đánh dấu vật đã chỉnh tay: công cụ bố trí môi trường (SevenDays/Build/Bố cục môi trường) không dời, không xoá vật này
    /// cùng mọi vật con của nó. Không ảnh hưởng gì lúc chơi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LayoutLock : MonoBehaviour { }
}
