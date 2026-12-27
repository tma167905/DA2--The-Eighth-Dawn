using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>
    /// Kiến thức người chơi: sách đã mở khóa (BOOKxx) và manh mối/mảnh đã ghi (CLxx, Lxx). Là LỚP MỎNG trên <see cref="WorldState"/>
    /// (cờ "Book_&lt;id&gt;", "Clue_&lt;id&gt;") nên tự lưu/khôi phục cùng WorldState, idempotent, không cộng dồn (GDD §5, §11.5).
    /// Không lưu đáp án đã chọn đúng hay sai.
    /// </summary>
    public sealed class KnowledgeState
    {
        readonly WorldState _world;
        public KnowledgeState(WorldState world) { _world = world; }

        public static FlagId BookFlag(BookId id) => new FlagId("Book_" + id.Value);
        public static FlagId ClueFlag(ClueId id) => new FlagId("Clue_" + id.Value);

        public bool HasBook(BookId id) => _world.IsSet(BookFlag(id));
        public bool HasClue(ClueId id) => _world.IsSet(ClueFlag(id));

        /// <summary>Mở khóa sách (đọc đúng). Trả true nếu mới.</summary>
        public bool UnlockBook(BookId id) => !id.IsEmpty && _world.Set(BookFlag(id));

        /// <summary>Ghi manh mối/mảnh một lần theo ID. Trả true nếu mới.</summary>
        public bool Learn(ClueId id) => !id.IsEmpty && _world.Set(ClueFlag(id));

        /// <summary>Số mảnh bí ẩn L01–L03 đã ghi (x/3).</summary>
        public int FragmentsFound()
        {
            int n = 0;
            for (int i = 1; i <= 3; i++) if (HasClue(new ClueId("L0" + i))) n++;
            return n;
        }
    }

    /// <summary>Câu hỏi ở lần mở sách đầu tiên (UI chỉ đọc). Trả lời đúng thì sách mở ra thành tài liệu lật trang (<see cref="DocumentState"/>).</summary>
    public sealed class BookReadState
    {
        public bool Visible;
        public BookDefinition Book;
        public string Feedback = string.Empty;
        public readonly MenuButtons Buttons = new MenuButtons();   // vùng bấm của từng đáp án
    }
}
