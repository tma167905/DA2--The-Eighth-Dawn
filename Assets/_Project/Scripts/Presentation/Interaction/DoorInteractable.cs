using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Cửa/cổng/lối tắt (S3.4). Khóa theo cờ (hiện lý do), mở = tắt <c>blocker</c> (hình + va chạm) và đặt <c>openedFlag</c>.
    /// Trạng thái mở dẫn xuất từ cờ nên Continue/Load khôi phục đúng. Lối tắt = cửa không có điều kiện, mở vĩnh viễn.
    /// </summary>
    public sealed class DoorInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] string prompt = "E — Mở";
        [SerializeField] FlagId[] requiredFlags;
        [SerializeField] string lockedReason = "Chưa mở được.";
        [SerializeField] FlagId openedFlag;          // bắt buộc có để lưu trạng thái
        [SerializeField] GameObject blocker;         // vật chắn (VisualRoot+CollisionRoot) bị tắt khi mở
        [SerializeField] Transform focusPoint;

        WorldState _world;

        public string Prompt => IsOpen ? "(đã mở)" : prompt;
        public Vector3 FocusPoint => focusPoint != null ? focusPoint.position : transform.position;
        public bool IsOpen => _world != null && _world.IsSet(openedFlag);

        void Start()
        {
            if (GameContext.Services == null || !GameContext.Services.TryGet(out _world))
            { Debug.LogError("[DoorInteractable] Thiếu WorldState.", this); return; }
            if (openedFlag.IsEmpty) Debug.LogWarning("[DoorInteractable] Chưa đặt openedFlag — trạng thái mở sẽ không được lưu.", this);
            Apply();
            _world.Changed += OnFlag;
        }

        void OnDestroy() { if (_world != null) _world.Changed -= OnFlag; }

        void OnFlag(FlagId f, bool v) { if (f == openedFlag) Apply(); }

        void Apply() { if (blocker != null) blocker.SetActive(!IsOpen); }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (IsOpen) return false;
            if (_world != null && !_world.AllSet(requiredFlags)) { reason = lockedReason; return false; }
            return true;
        }

        public void Interact()
        {
            if (_world == null || !_world.AllSet(requiredFlags)) return;
            _world.Set(openedFlag);
        }
    }
}
