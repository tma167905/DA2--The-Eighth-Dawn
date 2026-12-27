using System;
using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>
    /// Ánh xạ nhóm ứng viên vị trí (PickupCandidate.Group) → vật phẩm thật (S6.2, GDD §3.5/§4).
    /// Mỗi nhóm = đúng MỘT đơn vị; seed chọn 1 trong 2–3 vị trí của nhóm. Dữ liệu thiết kế (bất biến lúc chạy).
    /// </summary>
    [CreateAssetMenu(menuName = "SevenDays/Pickup Group Catalog", fileName = "PickupGroupCatalog")]
    public sealed class PickupGroupCatalog : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string group;
            public string item;          // mã GDD (MAT01...)
            public int amount;
            public bool nightOnly;       // AUX01 chỉ hiện ban đêm (GDD §4.2)
            public string variant;       // mẫu đá A/B/D/E (GDD v3.4 §3.3); rỗng = chuẩn
            public string requireFlag;   // chỉ lấy được khi cờ này đã bật (kho mở, R04 xong…); rỗng = luôn được
            public string lockedReason;  // câu hiện khi chưa lấy được
            public int strength;         // > 0: phải quét trước, chỉ lấy được khi chịu lực ≥ 70 (bãi phế liệu)
            public float wakeSeconds;    // > 0: ban ngày phải đánh thức mẫu chừng ấy giây đồng hồ game (bãi đá)
        }

        [SerializeField] Entry[] entries = new Entry[0];
        public Entry[] Entries => entries ?? Array.Empty<Entry>();

        public bool TryGet(string group, out Entry entry)
        {
            foreach (var e in Entries)
                if (string.Equals(e.group, group, StringComparison.Ordinal)) { entry = e; return true; }
            entry = default;
            return false;
        }
    }
}
