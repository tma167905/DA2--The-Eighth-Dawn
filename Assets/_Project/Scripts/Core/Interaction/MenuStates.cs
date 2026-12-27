using System.Collections.Generic;

namespace SevenDays.Core
{
    /// <summary>Danh sách đích hiển thị khi dùng cổng (UI đọc, không logic).</summary>
    public sealed class PortalMenuState
    {
        public struct Entry { public string AreaId; public string Name; public bool Open; public string Reason; }
        public bool Visible;
        public readonly List<Entry> Entries = new List<Entry>();
        public string Feedback = string.Empty;
        public float FeedbackUntil;
    }

    /// <summary>Hộp cảnh báo nghỉ đêm ngày 7: "Tiếp tục sửa chữa" (mặc định) / "Từ bỏ hành trình" (GDD §2.3).</summary>
    public sealed class RestPromptState
    {
        public bool Visible;
        public string Message = string.Empty;
        public float SecondsLeft;   // thời gian còn lại hiển thị trong hộp
    }
}
