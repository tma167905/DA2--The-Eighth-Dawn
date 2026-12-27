using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>Nhóm vật phẩm (GDD §4.1): MAT nguyên liệu · COM linh kiện · CON tiêu hao · AUX/RARE phụ · CRA thành phẩm (riêng, không tính vào 21 đơn vị).</summary>
    public enum ItemCategory { Material, Component, Consumable, Aux, Rare, Crafted, Tool, Book, Quest }

    /// <summary>
    /// Định nghĩa vật phẩm (dữ liệu thiết kế, bất biến). ID = mã GDD (MAT01, COM03, CON02, AUX01, RARE02...).
    /// Số lượng/giữ chỗ nằm ở runtime (Inventory) và save (DTO), không ở đây.
    /// </summary>
    [CreateAssetMenu(menuName = "SevenDays/Item", fileName = "Item_")]
    public sealed class ItemDefinition : Definition
    {
        [SerializeField] string displayName = "";
        [SerializeField] ItemCategory category;
        [SerializeField, TextArea] string description = "";
        [SerializeField] string[] relatedTasks = new string[0];   // R01... dùng cho "việc liên quan" trong túi đồ
        [SerializeField] int minimumUnits = 1;                    // số đơn vị tối thiểu để hoàn thiện máy (GDD §4)

        public string DisplayName => displayName;
        public ItemCategory Category => category;
        public string Description => description;
        public string[] RelatedTasks => relatedTasks ?? System.Array.Empty<string>();
        public int MinimumUnits => minimumUnits;
        public ItemId ItemId => new ItemId(Id);
    }
}
