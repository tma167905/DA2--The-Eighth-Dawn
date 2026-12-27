using SevenDays.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SevenDays.Presentation.Menu
{
    /// <summary>
    /// Menu tạm dừng (GDD v3.4 §2.2, đề cương FR01 và 5.3.3): Esc hoặc nút bánh răng khi đang đi lại → tiếp tục, cài đặt, về menu chính.
    /// Không có nút lưu: game tự lưu khi đổi buổi, qua cổng, xong việc sửa, đọc sách và khi rời ván.
    /// Mở = GameState.Paused nên đồng hồ đứng. Cũng giữ trang cài đặt dùng chung với menu chính.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        GameStateStack _state; PauseMenuState _ui; SettingsPage _settings;
        bool _wasPlaying;

        void Awake()
        {
            var s = GameContext.Services;
            if (s == null) { enabled = false; return; }
            s.TryGet(out _state); s.TryGet(out _ui);
            _settings = new SettingsPage();
            s.Register(_settings); s.Register(_settings.State);
            var pointer = Resources.Load<Texture2D>("UI/Cursor");
            if (pointer != null) Cursor.SetCursor(pointer, new Vector2(4f, 3f), CursorMode.Auto);
        }

        void OnDestroy() => _settings?.Restore();

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || _state == null || _ui == null) return;
            if (!_ui.Visible)
            {
                // Phải đang đi lại từ khung hình trước: phím Esc vừa đóng sổ, túi hay khoang sửa không mở luôn menu này.
                bool playing = _state.Current == GameState.Playing, ready = playing && _wasPlaying;
                _wasPlaying = playing;
                if (ready && (kb.escapeKey.wasPressedThisFrame || MenuInput.Click(_ui.Gear) == 0)) Open();
                return;
            }
            if (_settings.State.Visible) { _settings.Tick(kb); return; }
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            switch (MenuInput.Pick(kb, _ui.Buttons, PauseMenuState.Items.Length, ref _ui.Selected))
            {
                case 0: Close(); break;
                case 1: _ui.Note = string.Empty; _settings.Open(); break;
                case 2: Leave(); break;
            }
        }

        void Open()
        {
            if (!_state.Push(GameState.Paused)) return;
            _wasPlaying = false;
            _ui.Selected = 0; _ui.Note = string.Empty; _ui.Visible = true;
        }

        void Close()
        {
            _ui.Visible = false;
            _state.Remove(GameState.Paused);
        }

        static bool Save() => GameContext.Services.TryGet(out SaveSystem.SaveService save) && save.Save();

        bool _leaveAnyway;

        /// <summary>Lưu rồi mới rời ván. Không lưu được thì báo, bấm lần nữa mới rời.</summary>
        void Leave()
        {
            if (!_leaveAnyway && !Save())
            {
                _leaveAnyway = true;
                _ui.Note = "Không lưu được. Bấm lần nữa để rời ván mà không lưu.";
                return;
            }
            SceneManager.LoadScene(gameObject.scene.name, LoadSceneMode.Single);
        }
    }
}
