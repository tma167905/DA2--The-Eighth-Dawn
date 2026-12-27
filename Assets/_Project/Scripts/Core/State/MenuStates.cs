using System.Collections.Generic;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Core
{
    /// <summary>Vùng bấm chuột do HUD ghi lại khi vẽ (tính bằng điểm ảnh màn hình, gốc trên trái); lớp điều khiển chỉ hỏi con trỏ đang ở nút nào.</summary>
    public sealed class MenuButtons
    {
        readonly List<KeyValuePair<Rect, int>> _areas = new List<KeyValuePair<Rect, int>>();
        public void Clear() => _areas.Clear();
        public void Add(Rect screenPixels, int id) => _areas.Add(new KeyValuePair<Rect, int>(screenPixels, id));

        /// <summary>Mã nút dưới con trỏ (tọa độ Input System, gốc dưới trái); -1 nếu không có.</summary>
        public int At(Vector2 pointer)
        {
            var p = new Vector2(pointer.x, Screen.height - pointer.y);
            for (int i = _areas.Count - 1; i >= 0; i--) if (_areas[i].Key.Contains(p)) return _areas[i].Value;
            return -1;
        }
    }

    /// <summary>Menu tạm dừng (Esc khi đang đi lại). UI chỉ đọc.</summary>
    public sealed class PauseMenuState
    {
        public static readonly string[] Items = { "Tiếp tục", "Cài đặt", "Về menu chính" };
        public bool Visible;
        public int Selected;
        public string Note = string.Empty;
        public readonly MenuButtons Buttons = new MenuButtons();
        /// <summary>Nút bánh răng ở góc màn hình khi đang đi lại.</summary>
        public readonly MenuButtons Gear = new MenuButtons();
    }

    /// <summary>Cài đặt của người chơi (đề cương FR01): âm lượng, đồ họa, độ nhạy chuột. Lưu bằng PlayerPrefs, không nằm trong bản lưu.</summary>
    public sealed class SettingsState
    {
        public const string VolumeKey = "Settings_Volume", QualityKey = "Settings_Quality", SensitivityKey = "Settings_Sensitivity";
        public const int RowCount = 3, BackButton = 99;
        public const int MinSensitivity = 20, MaxSensitivity = 300;

        public bool Visible;
        public int Row;
        public int Volume = 100;         // phần trăm, 0–100
        public const int QualityCount = 3;
        public int Quality = QualityCount - 1;   // 0 Nhẹ, 1 Vừa, 2 Đẹp
        public int Sensitivity = 100;    // phần trăm so với mức thiết kế, 20–300
        public readonly MenuButtons Buttons = new MenuButtons();   // mã = hàng × 2 (giảm) hoặc hàng × 2 + 1 (tăng)

        public void Change(int row, int direction)
        {
            if (row == 0) Volume = Mathf.Clamp(Volume + 10 * direction, 0, 100);
            else if (row == 1) Quality = Mathf.Clamp(Quality + direction, 0, QualityCount - 1);
            else if (row == 2) Sensitivity = Mathf.Clamp(Sensitivity + 20 * direction, MinSensitivity, MaxSensitivity);
        }

        public static string RowName(int row) => row == 0 ? "Âm lượng" : row == 1 ? "Đồ họa" : "Độ nhạy chuột";

        public string ValueText(int row)
            => row == 0 ? Volume + " %" : row == 2 ? Sensitivity + " %" : Quality == 0 ? "Nhẹ" : Quality == 1 ? "Vừa" : "Đẹp";

        /// <summary>Vị trí trên thanh, 0–1.</summary>
        public float Fill(int row)
            => row == 0 ? Volume / 100f : row == 1 ? Quality / (QualityCount - 1f) : Mathf.InverseLerp(MinSensitivity, MaxSensitivity, Sensitivity);
    }
}
