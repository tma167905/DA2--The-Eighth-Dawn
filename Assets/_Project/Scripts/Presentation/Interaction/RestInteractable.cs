using SevenDays.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Nghỉ ngơi (S5.3, GDD §2.3): chỉ đặt ở căn cứ hoặc cạnh cổng. Nhảy tới lúc trời tối / sáng hôm sau; phần còn lại mất đi
    /// (mẻ nền chỉ tiến đúng số giây bỏ qua — qua sự kiện TimeManager.Advanced). Đêm cuối: hộp cảnh báo, Esc/N = tiếp tục (mặc định),
    /// Y = từ bỏ hành trình (→ kết thúc BE).
    /// </summary>
    public sealed class RestInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] string prompt = "E — Nghỉ ngơi";

        TimeManager _time;
        GameStateStack _state;
        RestPromptState _promptState;
        bool _open;

        public string Prompt => prompt;
        public Vector3 FocusPoint => transform.position;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _time); s.TryGet(out _state); s.TryGet(out _promptState);
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (_time == null || !_time.IsRunningPhase) { reason = "Không nghỉ được lúc này."; return false; }
            return true;
        }

        public void Interact()
        {
            if (_open || _time == null) return;
            var outcome = _time.Rest();
            if (outcome != RestOutcome.NeedsFinalConfirmation) return;

            _promptState.Message = "Đây là đêm cuối cùng. Nếu nghỉ bây giờ, kết nối với thế giới gốc sẽ mất.";
            _promptState.SecondsLeft = _time.PhaseRemaining;
            _promptState.Visible = true;
            _state.Push(GameState.Reading);
            _open = true;
        }

        void Update()
        {
            if (!_open) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame || kb.nKey.wasPressedThisFrame) { Close(); return; }
            if (kb.yKey.wasPressedThisFrame) { Close(); _time.ConfirmFinalRest(); }
        }

        void Close()
        {
            _open = false;
            _promptState.Visible = false;
            _state.Remove(GameState.Reading);
        }
    }
}
