using UnityEngine;

namespace SevenDays.Core
{
    /// <summary>
    /// Tên layer dùng trong game (khớp TagManager). Dùng hằng số này thay cho chuỗi "magic".
    /// Slot layer: Player=8, NPC=9, Interactable=10, Portal=11, WorldGeometry=12, Anchor=13, CameraBlock=14.
    /// Chỉ chứa hằng số/tra cứu, không giữ trạng thái.
    /// </summary>
    public static class GameLayers
    {
        public const string Player = "Player";
        public const string Npc = "NPC";
        public const string Interactable = "Interactable";
        public const string Portal = "Portal";
        public const string WorldGeometry = "WorldGeometry";
        public const string Anchor = "Anchor";
        /// <summary>Hình nhà, cây, cỗ máy chỉ để chặn camera; nhân vật và vật khác không va vào.</summary>
        public const string CameraBlock = "CameraBlock";

        /// <summary>Trả về index layer; ghi lỗi nếu layer chưa được tạo trong TagManager.</summary>
        public static int IndexOf(string layerName)
        {
            int index = LayerMask.NameToLayer(layerName);
            if (index < 0)
            {
                Debug.LogError($"[GameLayers] Layer '{layerName}' chưa tồn tại trong TagManager.");
            }
            return index;
        }

        public static LayerMask MaskOf(params string[] layerNames) => LayerMask.GetMask(layerNames);
    }
}
