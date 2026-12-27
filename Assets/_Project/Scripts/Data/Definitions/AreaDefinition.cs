using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>
    /// Khu vực: BASE, A01, A02, A03 (GDD §3.1). Mỗi khu một scene riêng; Persistent scene giữ trạng thái chung.
    /// </summary>
    [CreateAssetMenu(menuName = "SevenDays/Definitions/Area", fileName = "Area_")]
    public sealed class AreaDefinition : Definition
    {
        [SerializeField] string displayName;
        [SerializeField] string sceneName;          // tên scene trong Build Settings
        [SerializeField] string defaultSpawnId = "Spawn_Default";
        [SerializeField] bool isHub;                // BASE là điểm xuất phát, luôn về được

        [Header("Cổng dịch chuyển (GDD §3.1)")]
        [SerializeField] FlagId[] departureFlags;   // cờ cần để DÙNG cổng đặt trong khu này (BASE: xong R05)
        [SerializeField] string departureLockedReason = "";
        [SerializeField] FlagId[] openFlags;        // cờ cần để đích này MỞ (A02: CL03+ký hiệu; A03: CL05+Q08). Mở rồi giữ vĩnh viễn (cờ không bị gỡ)
        [SerializeField] string lockedReason = "";

        public AreaId AreaId => new AreaId(Id);
        public string DisplayName => displayName;
        public string SceneName => sceneName;
        public string DefaultSpawnId => defaultSpawnId;
        public bool IsHub => isHub;
        public FlagId[] DepartureFlags => departureFlags ?? System.Array.Empty<FlagId>();
        public string DepartureLockedReason => departureLockedReason;
        public FlagId[] OpenFlags => openFlags ?? System.Array.Empty<FlagId>();
        public string LockedReason => lockedReason;
    }
}
