using SevenDays.Core;
using SevenDays.Presentation.CameraSystem;
using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Bấm E → camera chuyển sang Anchor cố định (ẩn nhân vật, chuyển trạng thái Repair); Esc → thoát.
    /// Dùng lại cho khoang cỗ máy M01–M06 và bàn gia công/nghiên cứu (GDD §9.4). Chưa có workspace sửa chữa thật.
    /// </summary>
    public sealed class ViewAnchorInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] string prompt = "E — Xem cận cảnh";
        [SerializeField] Transform viewAnchor;     // Anchors/CameraAnchor
        [SerializeField] Transform focusPoint;
        [SerializeField] CameraDirector director;
        [SerializeField] GameState stateWhileActive = GameState.Repair;

        IGameInput _input;
        GameStateStack _state;
        bool _active;

        public string Prompt => prompt;
        public Vector3 FocusPoint => focusPoint != null ? focusPoint.position : transform.position;
        public bool IsActive => _active;

        public bool CanInteract(out string lockedReason) { lockedReason = string.Empty; return !_active; }

        void Start()
        {
            var s = GameContext.Services;
            if (s != null) { s.TryGet(out _input); s.TryGet(out _state); }
            if (director == null) director = FindFirstObjectByType<CameraDirector>();
        }

        public void Interact()
        {
            if (viewAnchor == null || director == null || _state == null) return;
            _active = true;
            _state.SetBase(stateWhileActive);
            director.EnterAnchored(viewAnchor);
        }

        void Update()
        {
            if (_active && _input != null && _input.CancelPressed) Exit();
        }

        public void Exit()
        {
            if (!_active) return;
            _active = false;
            director.ExitToExploration();
            _state.SetBase(GameState.Playing);
        }
    }
}
