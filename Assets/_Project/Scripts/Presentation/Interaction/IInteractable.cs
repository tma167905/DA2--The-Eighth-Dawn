using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Vật/NPC/thiết bị tương tác được bằng E. Chỉ nói chuyện qua giao diện này (không dựa vào mesh).
    /// Đặt component implement trên GameplayRoot; collider ở CollisionRoot (layer Interactable).
    /// </summary>
    public interface IInteractable
    {
        string Prompt { get; }
        Vector3 FocusPoint { get; }
        /// <summary>false → hiện lý do khóa (GDD: “khóa: lý do”).</summary>
        bool CanInteract(out string lockedReason);
        void Interact();
    }
}
