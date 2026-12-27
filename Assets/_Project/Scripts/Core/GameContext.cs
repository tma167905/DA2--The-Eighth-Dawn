using UnityEngine;

namespace SevenDays.Core
{
    /// <summary>
    /// Điểm truy cập DUY NHẤT tới ServiceRegistry của phiên chơi. GameRoot (Persistent scene) gán/gỡ.
    /// Chỉ giữ tham chiếu, không chứa logic. Các hệ thống nên nhận phụ thuộc lúc khởi tạo thay vì tra liên tục.
    /// </summary>
    public static class GameContext
    {
        public static ServiceRegistry Services { get; internal set; }

        /// <summary>Dành cho GameRoot (assembly khác) — gán/gỡ registry.</summary>
        public static void Set(ServiceRegistry services) => Services = services;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Services = null;
    }
}
