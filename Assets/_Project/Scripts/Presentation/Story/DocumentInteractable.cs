using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using UnityEngine;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Nhật ký, trang rời, sổ khách (GDD v3.4 §6.3, chương 7). E → đọc: GameState.Reading (0×). A/D, ←/→ hoặc chuột trái/phải lật trang, Esc đóng.
    /// Đọc lại được bất cứ lúc nào; trang bị xé tự hiện thêm khi đã tìm thấy.
    /// </summary>
    public sealed class DocumentInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] DocumentDefinition document;
        [SerializeField, Tooltip("Rỗng = luôn đọc được. Dùng cho đồ nằm trong kho khóa.")] FlagId requiredFlag;
        [SerializeField] string lockedReason = "";

        DocumentSession _session;

        public bool IsDiary => document != null && document.ReadFlag == StoryFlags.DiaryRead.Value;

        public string Prompt => document != null ? "E — Đọc " + document.Title : "E — Đọc";
        public Vector3 FocusPoint => transform.position;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            if (s.TryGet(out GameStateStack state) && s.TryGet(out DocumentState ui) && s.TryGet(out ToastState toast) && s.TryGet(out WorldState world))
                _session = new DocumentSession(state, ui, toast, world);
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (document == null || _session == null) { reason = "Chưa đọc được."; return false; }
            if (!requiredFlag.IsEmpty && (GameContext.Services == null || !GameContext.Services.TryGet(out WorldState w) || !w.IsSet(requiredFlag)))
            { reason = string.IsNullOrEmpty(lockedReason) ? "Chưa tới được." : lockedReason; return false; }
            return true;
        }

        public void Interact()
        {
            if (!CanInteract(out _)) return;
            _session.Open(document);
        }

        void Update() => _session?.Tick();

        void OnDisable() => _session?.Close();
    }
}
