using SevenDays.Core;
using SevenDays.Data;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>Dựng DayEventCatalog: tên ngày theo bảng GDD §2.4; chưa có sự kiện sáng nào (câu của Rowan ở ngày 1 đã bỏ vì GDD v3.4 không có). Số ngày là số Nolan đã chỉnh (GDD v3.4 §2.3).</summary>
    internal static class DayEventDataBuilder
    {
        public const string Path = "Assets/_Project/Data/Config/DayEventCatalog.asset";

        public static DayEventCatalog Ensure()
        {
            System.IO.Directory.CreateDirectory("Assets/_Project/Data/Config");
            var c = AssetDatabase.LoadAssetAtPath<DayEventCatalog>(Path);
            if (c == null) { c = ScriptableObject.CreateInstance<DayEventCatalog>(); AssetDatabase.CreateAsset(c, Path); }
            var titles = new DayTitleEntry[TimeManager.TotalDays];
            for (int i = 0; i < titles.Length; i++)
                titles[i] = new DayTitleEntry { title = SignalRules.DayName(i + 1), subtitle = SignalRules.DaysLeft(i + 1, TimeManager.TotalDays, false) };
            var events = new DayEventEntry[0];
            c.EditorSet(titles, events);
            AssetDatabase.SaveAssets();
            return c;
        }
    }
}
