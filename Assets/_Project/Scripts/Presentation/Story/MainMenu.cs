using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Menu chính khi mở game và sau mỗi kết thúc (GDD v3.4 §9.6, §10.2): chơi mới (hỏi lại nếu đang có bản lưu),
    /// tiếp tục từ save, cài đặt, thoát. Chọn bằng phím số, mũi tên + Enter hoặc chuột. Lúc mở menu game ở lớp phủ Paused nên đồng hồ đứng và cảnh mở đầu chờ.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        GameStateStack _state; MainMenuState _ui; SettingsPage _settings;
        bool _opened, _open;
        bool _continueQueued, _saveChecked;   // đã bấm "Tiếp tục" nhưng khu còn đang nạp; đã đọc tình trạng bản lưu
        int _openedFrame;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) { enabled = false; return; }
            s.TryGet(out _state); s.TryGet(out _ui); s.TryGet(out _settings);
            s.Register(this);
        }

        public bool IsOpen => _open;

        void Update()
        {
            if (_state == null || _ui == null) return;
            // Mở ở khung hình đầu: GameRoot.Start đặt lại trạng thái nền nên không mở trong Start.
            if (!_opened) { _opened = true; Open(); return; }
            if (!_open || Time.frameCount == _openedFrame) return;
            // SaveService có thể sẵn sàng sau khi menu mở: đọc lại tình trạng bản lưu đúng một lần.
            if (!_saveChecked && GameContext.Services.TryGet(out SaveSystem.SaveService ready) && ready.IsReady) RefreshSave(ready);
            if (_continueQueued) TryContinue();
            if (!_open) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            if (_settings != null && _settings.State.Visible) { _settings.Tick(kb); return; }
            if (_ui.ConfirmingNew)
            {
                int answer = kb.escapeKey.wasPressedThisFrame ? 1 : MenuInput.Pick(kb, _ui.Buttons, 2, ref _ui.Selected);
                if (answer < 0) return;
                _ui.ConfirmingNew = false;
                _ui.Selected = 1;
                if (answer != 0) return;
                if (GameContext.Services.TryGet(out SaveSystem.SaveService save)) save.DeleteSave();
                StartNew();
                return;
            }
            switch (MenuInput.Pick(kb, _ui.Buttons, 4, ref _ui.Selected))
            {
                case 0: AskNew(); break;
                case 1: Continue(); break;
                case 2: _settings?.Open(); break;
                case 3: Quit(); break;
            }
        }

        /// <summary>Lượt mới xóa bản lưu cũ (đề cương 5.3.3), nên có bản lưu thì phải hỏi lại; mặc định là giữ.</summary>
        void AskNew()
        {
            _continueQueued = false;
            if (!_saveChecked) { _ui.Note = "Đang kiểm tra bản lưu…"; return; }
            _ui.Note = string.Empty;
            if (!_ui.HasSave) { StartNew(); return; }
            _ui.ConfirmingNew = true;
            _ui.Selected = 1;
        }

        void Open()
        {
            if (!_state.Push(GameState.Paused)) return;
            _open = true;
            _openedFrame = Time.frameCount;
            Refresh();
            _ui.Visible = true;
        }

        void Refresh()
        {
            _ui.HasSave = _ui.SaveDamaged = false;
            _ui.Note = string.Empty;
            _saveChecked = false;
            if (GameContext.Services.TryGet(out SaveSystem.SaveService save) && save.IsReady) RefreshSave(save);
        }

        void RefreshSave(SaveSystem.SaveService save)
        {
            _saveChecked = true;
            _ui.HasSave = save.HasSave;
            _ui.SaveDamaged = !_ui.HasSave && save.HasDamagedSave;
            bool ended = _ui.HasSave && save.HasEndedSave;
            if (ended) _ui.Note = "Lượt đã lưu đã kết thúc. Tiếp tục sẽ xem lại kết thúc đó.";
            if (!_ui.ConfirmingNew) _ui.Selected = _ui.HasSave && !ended ? 1 : 0;
        }

        /// <summary>Đóng menu và chơi lượt mới (dùng cả cho kiểm thử tự động).</summary>
        public void StartNew()
        {
            if (!_opened) _opened = true;
            _continueQueued = false;
            Close();
        }

        void Continue()
        {
            _continueQueued = true;
            TryContinue();
        }

        /// <summary>Khu đang nạp thì giữ yêu cầu và chờ; bản lưu không dùng được thì báo và ở lại menu, không bao giờ rơi vào ván mới.</summary>
        void TryContinue()
        {
            if (!GameContext.Services.TryGet(out SaveSystem.SaveService save) || !save.CanLoadNow) { _ui.Note = "Đang mở bản lưu…"; return; }
            _continueQueued = false;
            RefreshSave(save);
            if (!_ui.HasSave)
            {
                _ui.Note = _ui.SaveDamaged ? "Bản lưu bị hỏng, không mở được. Hãy chọn Chơi mới." : "Chưa có bản lưu.";
                return;
            }
            _ui.Note = string.Empty;
            Close();
            if (save.Load()) return;
            Debug.LogWarning("[MainMenu] Không nạp được save.");
            Open();
            _ui.Note = "Không mở được bản lưu.";
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Close()
        {
            if (!_open) return;
            _open = false;
            _ui.Visible = false;
            _ui.ConfirmingNew = false;
            _state.Remove(GameState.Paused);
        }
    }
}
