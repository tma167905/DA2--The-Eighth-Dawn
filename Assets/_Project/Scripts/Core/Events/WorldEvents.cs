using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>Cờ thế giới đổi giá trị.</summary>
    public readonly struct FlagChanged
    {
        public readonly FlagId Flag;
        public readonly bool Value;
        public FlagChanged(FlagId flag, bool value) { Flag = flag; Value = value; }
    }

    /// <summary>Người chơi nhặt vật phẩm ở một điểm nhặt (Inventory ở GĐ6 sẽ lắng nghe; trước đó chỉ là sự kiện).</summary>
    public readonly struct PickupCollected
    {
        public readonly string PointId;
        public readonly ItemId Item;
        public readonly int Amount;
        public readonly string Variant;   // mẫu đá A/B/D/E…; rỗng = chuẩn
        public PickupCollected(string pointId, ItemId item, int amount, string variant = "") { PointId = pointId; Item = item; Amount = amount; Variant = variant ?? string.Empty; }
    }

    /// <summary>Người chơi mở khóa một cuốn sách (đọc đúng).</summary>
    public readonly struct BookRead
    {
        public readonly BookId Book;
        public BookRead(BookId book) { Book = book; }
    }

    /// <summary>Số lượng một vật phẩm trong túi đổi (Delta &gt; 0 nhận, &lt; 0 tiêu).</summary>
    public readonly struct InventoryChanged
    {
        public readonly ItemId Item;
        public readonly int Delta;
        public InventoryChanged(ItemId item, int delta) { Item = item; Delta = delta; }
    }

    /// <summary>Người chơi quét một điểm quan sát (ScanSpot). Knowledge/Quest ở GĐ6 sẽ xử lý.</summary>
    public readonly struct ScanPerformed
    {
        public readonly string SpotId;
        public ScanPerformed(string spotId) { SpotId = spotId; }
    }
}
