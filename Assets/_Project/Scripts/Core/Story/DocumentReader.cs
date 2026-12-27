using System.Collections.Generic;
using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>Trạng thái màn đọc tài liệu (UI chỉ đọc).</summary>
    public sealed class DocumentState
    {
        public bool Visible;
        public string Title = string.Empty;
        public string Heading = string.Empty;
        public string Body = string.Empty;
        public string RightHeading = string.Empty, RightBody = string.Empty;   // trang phải của sổ
        public bool Torn;    // sổ đang mở ở chỗ bị xé
        public int Page, PageCount;   // tính từ 1; với sổ là số lần mở (hai trang một lần)
        public UnityEngine.Texture2D Book, BookTorn, BookPage;   // Book trống = tờ giấy rời
        public UnityEngine.Texture2D Figure, RightFigure;   // hình minh họa của từng trang
        public int TextSize;   // 0 = cỡ chữ nhật ký
        public UnityEngine.Texture2D Background;
        public UnityEngine.Font Font;
    }

    /// <summary>
    /// Đọc nhật ký và các trang rời (thuần C#). Chỉ hiện trang đã tìm thấy; lật tới trang cuối thì bật cờ đã đọc một lần.
    /// Tài liệu dạng sổ mở hai trang một lần và dừng ở chỗ bị xé.
    /// </summary>
    public sealed class DocumentReader
    {
        readonly WorldState _world;
        struct View { public DocumentPage Left, Right; public bool Torn; }
        readonly List<View> _views = new List<View>();
        DocumentDefinition _doc;
        int _index;
        bool _leftOnly;   // lần mở cuối còn trống trang phải

        public DocumentReader(WorldState world) { _world = world; }

        public bool Active => _doc != null;
        /// <summary>Lần mở này là lần đầu đọc hết tài liệu.</summary>
        public bool JustFinished { get; private set; }

        public bool Open(DocumentDefinition doc)
        {
            if (doc == null || Active) return false;
            _views.Clear();
            _leftOnly = false;
            foreach (var p in doc.Pages)
                if (string.IsNullOrEmpty(p.requiredFlag) || _world.IsSet(new FlagId(p.requiredFlag))) Add(p, doc.IsBook);
            if (_views.Count == 0) return false;
            _doc = doc; _index = 0; JustFinished = false;
            CheckFinished();
            return true;
        }

        void Add(DocumentPage p, bool book)
        {
            if (!book) { _views.Add(new View { Left = p }); return; }
            if (_leftOnly)
            {
                var v = _views[_views.Count - 1];
                v.Right = p; v.Torn = p.torn; _views[_views.Count - 1] = v; _leftOnly = false;
            }
            else if (p.torn) _views.Add(new View { Right = p, Torn = true });
            else { _views.Add(new View { Left = p }); _leftOnly = true; }
        }

        public void Turn(int delta)
        {
            if (!Active) return;
            _index = System.Math.Max(0, System.Math.Min(_views.Count - 1, _index + delta));
            CheckFinished();
        }

        public void Close() => _doc = null;

        void CheckFinished()
        {
            if (_index == _views.Count - 1 && _world.Set(new FlagId(_doc.ReadFlag))) JustFinished = true;
        }

        public void Fill(DocumentState s)
        {
            s.Visible = Active;
            if (!Active) return;
            var v = _views[_index];
            s.Title = _doc.Title; s.Heading = v.Left.heading ?? string.Empty; s.Body = v.Left.body ?? string.Empty;
            s.RightHeading = v.Right.heading ?? string.Empty; s.RightBody = v.Right.body ?? string.Empty;
            s.Torn = v.Torn;
            s.Figure = v.Left.figure; s.RightFigure = v.Right.figure; s.TextSize = _doc.TextSize;
            s.Page = _index + 1; s.PageCount = _views.Count;
            s.Book = _doc.Book; s.BookTorn = _doc.BookTorn; s.BookPage = _doc.BookPage;
            s.Background = _doc.Background; s.Font = _doc.Font;
        }
    }
}
