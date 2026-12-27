using System;
using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>Một yêu cầu vật phẩm của việc sửa (GDD §6.3–6.10). consumed=false: công cụ/đồ cần có nhưng không bị trừ.</summary>
    [Serializable]
    public struct RepairRequirement
    {
        public string item;
        public string variant;
        public int amount;
        public bool consumed;
    }

    /// <summary>Một công việc R01–R24: mô-đun, cấp, trọng số (đơn vị 0,01 %), phụ thuộc, vật phẩm, sách. Dữ liệu thiết kế bất biến.</summary>
    [Serializable]
    public struct RepairTaskEntry
    {
        public string id;               // R01…R24
        public string module;           // M01…M06
        public int level;               // 1–3 (LV1/LV2/LV3)
        public int weightUnits;         // đơn vị 0,01 điểm % (tổng 10000; GDD §11.5.B)
        public string title;
        [TextAreaAttribute] public string manual;       // mô tả thao tác theo GDD
        public string[] prerequisites;  // việc phải Completed trước
        public RepairRequirement[] items;
        public string[] books;          // BOOKxx cần đã mở khóa
        public bool preInstalled;       // đã sửa sẵn từ đầu lượt chơi (M03, M04, M06; GDD v3.4 §5.1)
        public string output;   // thành phẩm nhận khi hoàn tất lần đầu (R06 → CRA05); rỗng = không
        [TextAreaAttribute] public string hintRule;   // gợi ý bậc 2 sau 15 giây: nêu quy tắc (GDD v3.4 §5.3)
        [TextAreaAttribute] public string hintSpot;   // gợi ý bậc 3 sau 30 giây: chỉ đúng chỗ
    }

    /// <summary>Danh mục 24 công việc sửa chữa (một asset), trong đó 12 việc đã làm sẵn. Trạng thái từng việc là runtime (MachineState) và save (DTO), không ở đây.</summary>
    [CreateAssetMenu(menuName = "SevenDays/Repair Catalog", fileName = "RepairCatalog")]
    public sealed class RepairCatalog : ScriptableObject
    {
        public const int TotalUnits = 10000;
        public const int ThresholdUnits = 8000;

        [SerializeField] RepairTaskEntry[] tasks = new RepairTaskEntry[0];
        public RepairTaskEntry[] Tasks => tasks ?? new RepairTaskEntry[0];

        public bool TryGet(string id, out RepairTaskEntry e)
        {
            foreach (var t in Tasks) if (t.id == id) { e = t; return true; }
            e = default; return false;
        }

#if UNITY_EDITOR
        public void EditorSet(RepairTaskEntry[] list) { tasks = list; UnityEditor.EditorUtility.SetDirty(this); }
#endif
    }
}
