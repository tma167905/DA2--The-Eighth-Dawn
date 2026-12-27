namespace SevenDays.Core
{
    /// <summary>
    /// Trạng thái lời nhắc tương tác hiện tại ("[E] …" hoặc lý do bị khóa). Do InteractionSensor ghi,
    /// UI đọc qua ServiceRegistry (UI không phụ thuộc Presentation).
    /// </summary>
    public sealed class InteractionPromptState
    {
        public bool Visible;
        public string Text = string.Empty;
        public string LockedReason = string.Empty;   // khác rỗng = đang bị khóa
        public string Feedback = string.Empty;       // phản hồi ngắn sau khi bấm E vào mục khóa
        public float FeedbackUntil;                  // Time.unscaledTime

        public void Clear() { Visible = false; Text = string.Empty; LockedReason = string.Empty; }
    }
}
