using System;

namespace SevenDays.Save
{
    /// <summary>Một dòng túi đồ trong save: mã vật phẩm + biến thể + số lượng + số đang giữ chỗ cho mẻ (GDD §4.5, §11.5.D).</summary>
    [Serializable]
    public sealed class InventoryEntryDto
    {
        public string Id = "";
        public string Variant = "";
        public int Count;
        public int Reserved;
    }
}
