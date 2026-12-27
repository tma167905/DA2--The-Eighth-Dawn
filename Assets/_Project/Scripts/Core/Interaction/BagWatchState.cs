using System.Collections.Generic;
using SevenDays.Data;

namespace SevenDays.Core
{
    public enum BagWatchMode { None, Bag, Watch }

    /// <summary>Bốn thẻ của đồng hồ (GDD v3.4 §2.2).</summary>
    public enum WatchTab { Map = 0, Journal, Machine, Signal }

    /// <summary>Một dòng trong túi: vật phẩm, hoặc tài liệu đọc lại được (nhật ký).</summary>
    public readonly struct BagRow
    {
        public readonly ItemStack Stack; public readonly DocumentDefinition Document;
        public BagRow(ItemStack stack) { Stack = stack; Document = null; }
        public BagRow(DocumentDefinition document) { Stack = default; Document = document; }
    }

    /// <summary>Trạng thái hiển thị túi đồ (Tab) / đồng hồ (Q). Chỉ là dữ liệu cho UI; mở = GameState.Reading (0×).</summary>
    public sealed class BagWatchState
    {
        public static readonly string[] TabNames = { "Quét & Bản đồ", "Nhật ký", "Máy", "Tín hiệu" };
        public BagWatchMode Mode;
        public WatchTab Tab;
        public readonly List<BagRow> Rows = new List<BagRow>();
        public int Selected;
        public readonly MenuButtons Buttons = new MenuButtons();
    }

    /// <summary>Nhật ký quét (tab "Quét &amp; Bản đồ" của đồng hồ): số liệu thô + đơn vị, không đánh dấu mẫu đạt (GDD §3.5).</summary>
    public sealed class ScanLog
    {
        public readonly struct Entry
        {
            public readonly string SpotId, Text;
            public Entry(string spotId, string text) { SpotId = spotId; Text = text; }
        }

        readonly List<Entry> _entries = new List<Entry>();
        public IReadOnlyList<Entry> Entries => _entries;
        public const int MaxEntries = 30;

        public void Add(string spotId, string text)
        {
            _entries.Add(new Entry(spotId, text));
            if (_entries.Count > MaxEntries) _entries.RemoveAt(0);
        }
    }
}
