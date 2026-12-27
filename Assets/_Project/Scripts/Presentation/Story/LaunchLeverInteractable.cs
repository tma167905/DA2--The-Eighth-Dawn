using SevenDays.Core;
using SevenDays.Presentation.Interaction;
using UnityEngine;

namespace SevenDays.Presentation.Story
{
    /// <summary>Cần khởi động cỗ máy (GDD v3.4 §9.4). Chưa đủ điều kiện thì nói rõ lý do; còn lại giao cho <see cref="StoryDirector"/>.</summary>
    public sealed class LaunchLeverInteractable : MonoBehaviour, IInteractable
    {
        StoryDirector _story;

        public string Prompt => "E — Gạt cần khởi động";
        public Vector3 FocusPoint => transform.position;

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (_story == null && (GameContext.Services == null || !GameContext.Services.TryGet(out _story))) { reason = "Máy chưa sẵn sàng."; return false; }
            return _story.CheckLaunch(out reason) != LaunchStatus.Locked;
        }

        public void Interact()
        {
            if (CanInteract(out _)) _story.RequestLaunch();
        }
    }
}
