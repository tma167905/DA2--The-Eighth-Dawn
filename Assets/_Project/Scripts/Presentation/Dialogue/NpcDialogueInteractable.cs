using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Dialogue
{
    /// <summary>
    /// Hội thoại với NPC (S6.4, GDD §8): E → thoại; GameState.Dialogue (0×, dừng đồng hồ). Trong lúc thoại NPC giữ nguyên vị trí
    /// (<see cref="NpcBusyState"/>), đổi điểm đứng sau khi đóng. Phím số chọn; hết lời thì tự đóng sau vài giây; Esc đóng bất cứ lúc nào (tiến độ giữ nguyên vì là cờ).
    /// </summary>
    public sealed class NpcDialogueInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] DialogueDefinition dialogue;

        WorldState _world; KnowledgeState _know; GameStateStack _state; NpcBusyState _busy; DialogueState _ui;
        DialogueRunner _runner;
        bool _open;
        int _openedFrame;
        static readonly Key[] Digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        static readonly Key[] Pad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        public string Prompt => dialogue != null ? "E — Nói chuyện với " + dialogue.SpeakerName : "E — Nói chuyện";
        public Vector3 FocusPoint => transform.position;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _world); s.TryGet(out _know); s.TryGet(out _state); s.TryGet(out _busy); s.TryGet(out _ui);
            if (_world != null && _know != null) _runner = new DialogueRunner(_world, _know);
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (dialogue == null || _runner == null || _ui == null) { reason = "Chưa sẵn sàng."; return false; }
            return true;
        }

        public void Interact()
        {
            if (_open || !CanInteract(out _) || !_runner.Begin(dialogue)) return;
            _busy.Begin(dialogue.NpcId);
            _state.Push(GameState.Dialogue);
            _open = true;
            _endsAt = -1f;
            _openedFrame = Time.frameCount;
            _runner.Fill(_ui);
        }

        // Resolve dialogue after world interaction, so E cannot immediately reopen it.
        void LateUpdate()
        {
            if (!_open || _openedFrame == Time.frameCount || _state.Current != GameState.Dialogue) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            bool confirm = kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ||
                           kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            int count = _ui.Choices.Count;
            if (_runner.IsFinished || count == 0)
            {
                // Hết lời: tự đóng sau khi kịp đọc câu cuối (hoặc bấm E để đóng ngay).
                if (_endsAt < 0f) _endsAt = Time.unscaledTime + AutoCloseSeconds(_ui.Text);
                if (confirm || Time.unscaledTime >= _endsAt) Close();
                return;
            }
            _endsAt = -1f;
            for (int i = 0; i < count && i < Digits.Length; i++)
                if (kb[Digits[i]].wasPressedThisFrame || kb[Pad[i]].wasPressedThisFrame)
                {
                    SelectChoice(i);
                    return;
                }
            if (kb.downArrowKey.wasPressedThisFrame) _ui.Selected = (_ui.Selected + 1) % count;
            else if (kb.upArrowKey.wasPressedThisFrame) _ui.Selected = (_ui.Selected + count - 1) % count;
            else if (confirm) SelectChoice(_ui.Selected);
        }

        float _endsAt = -1f;

        /// <summary>Thời gian giữ câu cuối trên màn hình trước khi tự đóng: đủ để đọc hết.</summary>
        public static float AutoCloseSeconds(string text) => Mathf.Clamp(1.6f + (text?.Length ?? 0) * 0.05f, 2.2f, 7f);

        void SelectChoice(int index)
        {
            _runner.Choose(index);
            if (!_runner.Active) { Close(); return; }
            _runner.Fill(_ui);
        }

        void Close()
        {
            _open = false;
            _runner.End();
            _ui.Visible = false;
            _busy.End(dialogue.NpcId);
            _state.Remove(GameState.Dialogue);
        }

        void OnDisable() { if (_open && _state != null) Close(); }
    }
}
