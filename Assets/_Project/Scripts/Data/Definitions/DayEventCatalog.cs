using System;
using UnityEngine;

namespace SevenDays.Data
{
    [Serializable] public struct DayTitleEntry { public string title; public string subtitle; }

    /// <summary>Sự kiện sáng (GDD §8.3 DayEvent): hiện đúng một lần vào đầu ngày <c>day</c>, không tạo khóa bắt buộc.</summary>
    [Serializable] public struct DayEventEntry { public int day; public string id; public string speaker; public string text; }

    /// <summary>
    /// Dữ liệu mở ngày + sự kiện sáng (S6.5, GDD §2.4 màn mở ngày, §8.3). Dữ liệu thiết kế bất biến;
    /// "đã hiện" là cờ <c>DayEvent_&lt;id&gt;</c> trong WorldState.
    /// </summary>
    [CreateAssetMenu(menuName = "SevenDays/Day Event Catalog", fileName = "DayEventCatalog")]
    public sealed class DayEventCatalog : ScriptableObject
    {
        [SerializeField] DayTitleEntry[] titles = new DayTitleEntry[0];
        [SerializeField] DayEventEntry[] events = new DayEventEntry[0];

        public DayTitleEntry[] Titles => titles ?? new DayTitleEntry[0];
        public DayEventEntry[] Events => events ?? new DayEventEntry[0];

        public bool TryGetTitle(int day, out DayTitleEntry t)
        {
            int i = day - 1;
            if (i >= 0 && i < Titles.Length) { t = Titles[i]; return true; }
            t = default; return false;
        }

#if UNITY_EDITOR
        public void EditorSet(DayTitleEntry[] t, DayEventEntry[] e)
        {
            titles = t; events = e;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
