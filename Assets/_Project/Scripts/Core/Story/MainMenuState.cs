using System.Collections.Generic;

namespace SevenDays.Core
{
    /// <summary>Menu chính (GDD v3.4 §9.6, §10.2): chơi mới, tiếp tục, xem thẻ tri thức đã mở. UI chỉ đọc.</summary>
    public sealed class MainMenuState
    {
        public bool Visible;
        public bool ConfirmingNew;   // đang hỏi lại vì chơi mới sẽ xóa bản lưu
        public int Selected;
        public readonly MenuButtons Buttons = new MenuButtons();
        public bool HasSave;
        public bool SaveDamaged;   // có file lưu nhưng không đọc được
        public string Note = string.Empty;

        /// <summary>Trang "Thử sửa chữa": danh sách việc, sau đó là nút quay lại (mã = số dòng) và nút khởi động cỗ máy (mã = số dòng + 1).</summary>
        public bool PracticeOpen;
        public int PracticeSelected;
        public readonly List<PracticeRow> Practice = new List<PracticeRow>();
        public struct PracticeRow { public string Id, Title, Module; public bool Done; }
        public int PracticeDone { get { int n = 0; foreach (var p in Practice) if (p.Done) n++; return n; } }
        /// <summary>Đã sửa xong mọi việc: khởi động được cỗ máy để xem cảnh trở về.</summary>
        public bool PracticeComplete => Practice.Count > 0 && PracticeDone == Practice.Count;
    }
}
