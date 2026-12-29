using System.Collections.Generic;
using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>Màn hoạt cảnh chữ: đối chất, bảng khởi động, kết thúc, thẻ tri thức. UI chỉ đọc.</summary>
    public sealed class StoryScreenState
    {
        public bool Visible;
        public bool Fullscreen;   // kết thúc: che toàn bộ màn hình
        public bool Space;        // nền trời sao của mọi trang kết thúc; không có thì nền đen (cảnh mở đầu)
        public UnityEngine.Texture2D Image;
        public string Heading = string.Empty;
        public string Body = string.Empty;
        public string Footer = string.Empty;
        public string Hint = string.Empty;
        public readonly List<string> Choices = new List<string>();

        // Trang lật số ngày: UI tự đếm giờ từ lúc FlipSerial đổi (Core không giữ đồng hồ thật).
        public int FlipSerial;
        public string FlipFrom = string.Empty, FlipTo = string.Empty;
        public int FlipFromNumber, FlipToNumber;
        public bool Flipping => FlipFrom.Length > 0;

        public void Clear()
        {
            Visible = Fullscreen = Space = false; Image = null;
            Heading = Body = Footer = Hint = string.Empty;
            FlipFrom = FlipTo = string.Empty; FlipFromNumber = FlipToNumber = 0;
            Choices.Clear();
        }
    }

    /// <summary>Lật từng trang của một <see cref="StorySequence"/> (thuần C#).</summary>
    public sealed class StoryPlayer
    {
        public const string NextHint = "Bấm chuột trái để tiếp tục";
        StoryPage[] _pages;
        int _index, _day, _realDay;

        public bool Active => _pages != null;

        /// <summary>false nếu chuỗi không có trang nào.</summary>
        public bool Begin(StorySequence sequence, int day, int realDay)
        {
            if (sequence.pages == null || sequence.pages.Length == 0) return false;
            _pages = sequence.pages; _index = 0; _day = day; _realDay = realDay;
            return true;
        }

        /// <summary>Sang trang kế. false khi đã hết (chuỗi tự đóng).</summary>
        public bool Next()
        {
            if (!Active) return false;
            if (++_index < _pages.Length) return true;
            _pages = null;
            return false;
        }

        public void Fill(StoryScreenState s)
        {
            if (!Active) return;
            var p = _pages[_index];
            s.Heading = Expand(p.heading); s.Body = Expand(p.body);
            if (p.flipDay)
            {
                s.FlipFrom = SignalRules.DayName(_day); s.FlipTo = SignalRules.DayName(_realDay);
                s.FlipFromNumber = _day; s.FlipToNumber = _realDay;
                s.FlipSerial++;
            }
            else { s.FlipFrom = s.FlipTo = string.Empty; }
            s.Image = p.image;
            s.Choices.Clear(); s.Footer = string.Empty;
            s.Hint = NextHint;
            s.Visible = true;
        }

        string Expand(string text) => string.IsNullOrEmpty(text) ? string.Empty
            : text.Replace("{day}", SignalRules.DayName(_day)).Replace("{realDay}", SignalRules.DayName(_realDay));
    }
}
