using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>
    /// Sách bản địa BOOK01–03 (GDD §5, bảng Kiến thức). Dữ liệu thiết kế bất biến. Khi đọc, người chơi chọn 1 trong 2–3 cách
    /// nối nguyên lý sách với dữ liệu gốc: đúng → mở quyển sách để lật xem; sai → phản hồi lý do, thử lại miễn phí.
    /// </summary>
    [CreateAssetMenu(menuName = "SevenDays/Book", fileName = "Book_")]
    public sealed class BookDefinition : Definition
    {
        [SerializeField] string title = "";
        [SerializeField, TextArea] string body = "";
        [SerializeField, TextArea] string question = "";
        [SerializeField] string[] options = new string[0];
        [SerializeField] int correctIndex;
        [SerializeField, TextArea] string[] wrongFeedback = new string[0];   // cùng chỉ số với options (rỗng ở đáp án đúng)
        [SerializeField] DocumentDefinition document;                        // các trang sách, mở sau khi chọn đúng

        public BookId BookId => new BookId(Id);
        public string Title => title;
        public string Body => body;
        public string Question => question;
        public string[] Options => options ?? new string[0];
        public int CorrectIndex => correctIndex;
        public DocumentDefinition Document => document;
        public string WrongFeedback(int i) => wrongFeedback != null && i >= 0 && i < wrongFeedback.Length ? wrongFeedback[i] : string.Empty;
    }
}
