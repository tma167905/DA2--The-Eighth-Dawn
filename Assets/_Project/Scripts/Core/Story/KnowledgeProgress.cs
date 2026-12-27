namespace SevenDays.Core
{
    /// <summary>Thẻ tri thức đã mở qua nhiều lượt chơi, gói trong một số nguyên (mỗi kết thúc một bit). Nơi lưu do tầng trên lo.</summary>
    public sealed class KnowledgeProgress
    {
        public const int Total = 4;
        /// <summary>Khóa PlayerPrefs lưu thẻ đã mở, giữ qua các lượt chơi (GDD v3.4 §9.6).</summary>
        public const string PrefsKey = "TheEighthDawn.Knowledge";

        public KnowledgeProgress(int mask = 0) { Mask = mask & ((1 << Total) - 1); }

        public int Mask { get; private set; }

        public int Count
        {
            get { int n = 0; for (int i = 0; i < Total; i++) if ((Mask & (1 << i)) != 0) n++; return n; }
        }

        public bool Has(EndingId id) => id != EndingId.None && (Mask & Bit(id)) != 0;

        /// <summary>true nếu thẻ này vừa được mở lần đầu.</summary>
        public bool Unlock(EndingId id)
        {
            if (id == EndingId.None || Has(id)) return false;
            Mask |= Bit(id);
            return true;
        }

        static int Bit(EndingId id) => 1 << ((int)id - 1);
    }
}
