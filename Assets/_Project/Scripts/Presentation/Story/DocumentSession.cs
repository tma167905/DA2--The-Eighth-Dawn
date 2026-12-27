using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Một lần đọc tài liệu: đẩy GameState.Reading, lật trang (A/D, ←/→, chuột trái/phải), đóng bằng Esc hoặc chuột trái ở trang cuối.
    /// Dùng chung cho vật đọc được trong map và cho nhật ký mở từ túi đồ.
    /// </summary>
    public sealed class DocumentSession
    {
        readonly GameStateStack _state; readonly DocumentState _ui; readonly ToastState _toast; readonly DocumentReader _reader;
        DocumentDefinition _document;
        int _openedFrame;

        public DocumentSession(GameStateStack state, DocumentState ui, ToastState toast, WorldState world)
        { _state = state; _ui = ui; _toast = toast; _reader = new DocumentReader(world); }

        public bool IsOpen => _document != null;

        public bool Open(DocumentDefinition document)
        {
            if (IsOpen || !_reader.Open(document)) return false;
            _document = document;
            _state.Push(GameState.Reading);
            _openedFrame = Time.frameCount;
            _reader.Fill(_ui);
            return true;
        }

        public void Tick()
        {
            var kb = Keyboard.current;
            if (!IsOpen || kb == null) return;
            if (Time.frameCount == _openedFrame) return;   // phím/chuột vừa mở sổ không lật luôn trang đầu
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            var mouse = Mouse.current;
            bool left = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool right = mouse != null && mouse.rightButton.wasPressedThisFrame;
            int delta = left || kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame ? 1
                : right || kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame ? -1 : 0;
            if (delta == 0) return;
            // Trang cuối: chuột trái gấp sổ lại.
            if (delta > 0 && left && _ui.Page >= _ui.PageCount) { Close(); return; }
            _reader.Turn(delta);
            _reader.Fill(_ui);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (_reader.JustFinished && !string.IsNullOrEmpty(_document.ClosingLine))
            {
                _toast.Text = _document.ClosingLine; _toast.Until = Time.unscaledTime + 8f;
            }
            _document = null;
            _reader.Close();
            _ui.Visible = false;
            _state.Remove(GameState.Reading);
        }
    }
}
