using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>Danh sách mọi ItemDefinition (kéo thả); GameRoot nạp vào DefinitionRegistry khi khởi động.</summary>
    [CreateAssetMenu(menuName = "SevenDays/Item Catalog", fileName = "ItemCatalog")]
    public sealed class ItemCatalog : ScriptableObject
    {
        [SerializeField] ItemDefinition[] items = new ItemDefinition[0];
        public ItemDefinition[] Items => items ?? System.Array.Empty<ItemDefinition>();
    }
}
