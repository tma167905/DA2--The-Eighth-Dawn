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
    }
}
