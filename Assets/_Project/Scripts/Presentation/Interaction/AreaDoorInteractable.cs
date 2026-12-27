using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Cửa thử chuyển khu (chỉ để kiểm S3.1). Cổng dịch chuyển thật (điều kiện, 0×, tiêu tốn giờ) là S5.4.
    /// </summary>
    public sealed class AreaDoorInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] AreaDefinition target;
        [SerializeField] string spawnId = "";

        public string Prompt => target != null ? $"E — Đến {target.DisplayName}" : "E — (chưa cấu hình)";
        public Vector3 FocusPoint => transform.position;
        public bool CanInteract(out string lockedReason) { lockedReason = string.Empty; return target != null; }

        public void Interact()
        {
            if (GameContext.Services != null && GameContext.Services.TryGet<IAreaService>(out var areas))
                areas.GoTo(target.AreaId, spawnId, 0f);
        }
    }
}
