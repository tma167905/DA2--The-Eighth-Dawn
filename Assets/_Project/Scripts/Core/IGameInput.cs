using UnityEngine;

namespace SevenDays.Core
{
    /// <summary>
    /// Ngữ cảnh input. Quyết định hành động nào được phép (GDD §2.2, §9.4).
    /// Blocked: không nhận gì. Exploration: di chuyển + nhìn + tương tác. Interaction: chỉ chuột/Esc/Tab/Q (sửa chữa, hội thoại, menu).
    /// </summary>
    public enum InputContext
    {
        Blocked = 0,
        Exploration = 1,
        Interaction = 2,
    }

    /// <summary>
    /// Giao diện input độc lập thiết bị. Gameplay/Presentation chỉ dùng giao diện này,
    /// không đọc trực tiếp Input System, để test và khóa input theo trạng thái được.
    /// Các cờ "Pressed" chỉ đúng trong frame xảy ra sự kiện.
    /// </summary>
    public interface IGameInput
    {
        InputContext Context { get; set; }

        /// <summary>WASD, đã chuẩn hóa ≤ 1. Zero khi ngoài Exploration.</summary>
        Vector2 Move { get; }
        /// <summary>Delta chuột (nhìn). Zero khi ngoài Exploration.</summary>
        Vector2 Look { get; }
        /// <summary>Vị trí con trỏ (pixel). Hợp lệ ở Interaction.</summary>
        Vector2 Pointer { get; }

        bool InteractPressed { get; }   // E
        bool InventoryPressed { get; }  // Tab
        bool WatchPressed { get; }      // Q
        bool CancelPressed { get; }     // Esc
        bool PrimaryPressed { get; }    // chuột trái (frame bấm)
        bool PrimaryHeld { get; }       // chuột trái đang giữ (kéo thả)
        bool PrimaryReleased { get; }
        bool SecondaryPressed { get; }  // chuột phải
    }
}
