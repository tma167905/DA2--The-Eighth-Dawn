using SevenDays.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace SevenDays.Presentation.Menu
{
    /// <summary>Chọn mục trong menu dọc bằng phím số, mũi tên + Enter hoặc chuột.</summary>
    public static class MenuInput
    {
        static readonly Key[] Digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };

        /// <summary>Vừa bấm trúng một nút hay chọn một mục (AudioDirector phát tiếng bấm).</summary>
        public static event System.Action Pressed;

        public static bool Enter(Keyboard kb) => kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
        public static int Digit(Keyboard kb, int count)
        {
            for (int i = 0; i < count && i < Digits.Length; i++) if (kb[Digits[i]].wasPressedThisFrame) return i;
            return -1;
        }

        /// <summary>Nút dưới con trỏ khi vừa bấm chuột trái; -1 nếu không bấm trúng.</summary>
        public static int Click(MenuButtons buttons)
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return -1;
            int hit = buttons.At(Mouse.current.position.ReadValue());
            if (hit >= 0) Pressed?.Invoke();
            return hit;
        }

        /// <summary>Trả về mục được kích hoạt trong khung hình này, hoặc -1. <paramref name="selected"/> theo mũi tên và con trỏ.</summary>
        public static int Pick(Keyboard kb, MenuButtons buttons, int count, ref int selected)
        {
            if (kb.upArrowKey.wasPressedThisFrame) selected = (selected + count - 1) % count;
            if (kb.downArrowKey.wasPressedThisFrame) selected = (selected + 1) % count;
            var mouse = Mouse.current;
            if (mouse != null && mouse.delta.ReadValue().sqrMagnitude > 0f)
            {
                int over = buttons.At(mouse.position.ReadValue());
                if (over >= 0 && over < count) selected = over;
            }
            int hit = Click(buttons);
            if (hit >= 0 && hit < count) return selected = hit;
            int digit = Digit(kb, count);
            if (digit >= 0) { Pressed?.Invoke(); return selected = digit; }
            if (!Enter(kb)) return -1;
            Pressed?.Invoke();
            return selected;
        }
    }

    /// <summary>
    /// Trang cài đặt dùng chung cho menu chính và menu tạm dừng: âm lượng, đồ họa, độ nhạy chuột (đề cương FR01).
    /// Đổi là áp dụng và ghi PlayerPrefs ngay.
    /// </summary>
    public sealed class SettingsPage
    {
        public readonly SettingsState State = new SettingsState();
        readonly float _lodBias;

        bool _cameraRead, _msaa, _shadows, _post; AntialiasingMode _aa;

        public SettingsPage()
        {
            _lodBias = QualitySettings.lodBias;
            State.Volume = Mathf.Clamp(PlayerPrefs.GetInt(SettingsState.VolumeKey, 100), 0, 100);
            State.Quality = Mathf.Clamp(PlayerPrefs.GetInt(SettingsState.QualityKey, SettingsState.QualityCount - 1), 0, SettingsState.QualityCount - 1);
            State.Sensitivity = Mathf.Clamp(PlayerPrefs.GetInt(SettingsState.SensitivityKey, 100), SettingsState.MinSensitivity, SettingsState.MaxSensitivity);
            Apply();
        }

        void Apply()
        {
            AudioListener.volume = State.Volume / 100f;
            // Bản Windows chỉ có một mức chất lượng trong Project Settings, nên ba mức chỉnh ngay trên camera, không sửa asset nào:
            // Nhẹ = không bóng đổ, không khử răng cưa, không hậu kỳ, đổi lưới nhẹ sớm; Vừa = có bóng đổ, đổi lưới nhẹ sớm hơn một chút; Đẹp = như thiết kế.
            QualitySettings.lodBias = _lodBias * (State.Quality == 0 ? 0.5f : State.Quality == 1 ? 0.75f : 1f);
            var cam = Camera.main;
            if (cam == null) return;
            if (!_cameraRead) { _cameraRead = true; _aa = cam.GetUniversalAdditionalCameraData().antialiasing; _msaa = cam.allowMSAA; _post = cam.GetUniversalAdditionalCameraData().renderPostProcessing; _shadows = cam.GetUniversalAdditionalCameraData().renderShadows; }
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderShadows = _shadows && State.Quality > 0;
            data.renderPostProcessing = _post && State.Quality > 0;
            data.antialiasing = State.Quality > 0 ? _aa : AntialiasingMode.None;
            cam.allowMSAA = _msaa && State.Quality > 0;
        }

        /// <summary>Trả Editor về mức cũ khi dừng chơi.</summary>
        public void Restore()
        {
            AudioListener.volume = 1f;
            QualitySettings.lodBias = _lodBias;
        }

        public void Open() { State.Row = 0; State.Visible = true; }
        public void Close() => State.Visible = false;

        public void Tick(Keyboard kb)
        {
            if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { Close(); return; }
            if (kb.upArrowKey.wasPressedThisFrame) State.Row = (State.Row + SettingsState.RowCount - 1) % SettingsState.RowCount;
            if (kb.downArrowKey.wasPressedThisFrame) State.Row = (State.Row + 1) % SettingsState.RowCount;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Change(State.Row, -1);
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Change(State.Row, 1);
            int hit = MenuInput.Click(State.Buttons);
            if (hit == SettingsState.BackButton) Close();
            else if (hit >= 0) { State.Row = hit / 2; Change(State.Row, hit % 2 == 0 ? -1 : 1); }
        }

        void Change(int row, int direction)
        {
            State.Change(row, direction);
            Apply();
            PlayerPrefs.SetInt(SettingsState.VolumeKey, State.Volume);
            PlayerPrefs.SetInt(SettingsState.QualityKey, State.Quality);
            PlayerPrefs.SetInt(SettingsState.SensitivityKey, State.Sensitivity);
            PlayerPrefs.Save();
        }
    }
}
