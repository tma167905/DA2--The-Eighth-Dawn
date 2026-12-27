using System;
using System.Collections.Generic;
using SevenDays.Data;
using SevenDays.Save;

namespace SevenDays.Core
{
    /// <summary>Một khoản vật phẩm (mã + số lượng + biến thể công thức/linh kiện, rỗng = chuẩn).</summary>
    public readonly struct ItemStack
    {
        public readonly ItemId Item;
        public readonly int Amount;
        public readonly string Variant;
        public ItemStack(ItemId item, int amount, string variant = "") { Item = item; Amount = amount; Variant = variant ?? string.Empty; }
    }

    /// <summary>
    /// Túi đồ runtime (S6.1, GDD §4.1/§4.5). Xếp chồng theo (mã, biến thể). Hỗ trợ GIỮ CHỖ nguyên tử cho mẻ gia công:
    /// Reserve → (Commit | Release). Mọi thao tác nhiều khoản là tất-cả-hoặc-không; không tiêu trùng, không mất khi hủy/tải lại.
    /// Thuần C#; Snapshot/Restore qua DTO riêng (Save).
    /// </summary>
    public sealed class Inventory
    {
        sealed class Entry { public ItemId Item; public string Variant; public int Count; public int Reserved; }

        readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        /// <summary>(vật phẩm, thay đổi số lượng tổng) — mọi thay đổi Count.</summary>
        public event Action<ItemId, int> Changed;

        static string Key(ItemId id, string variant) => id.Value + "|" + (variant ?? string.Empty);

        public int Count(ItemId id, string variant = "") => _entries.TryGetValue(Key(id, variant), out var e) ? e.Count : 0;
        public int Reserved(ItemId id, string variant = "") => _entries.TryGetValue(Key(id, variant), out var e) ? e.Reserved : 0;
        public int Available(ItemId id, string variant = "") => _entries.TryGetValue(Key(id, variant), out var e) ? e.Count - e.Reserved : 0;

        /// <summary>Tổng số mọi biến thể của một mã (hiển thị).</summary>
        public int TotalCount(ItemId id)
        {
            int n = 0;
            foreach (var e in _entries.Values) if (e.Item == id) n += e.Count;
            return n;
        }

        public IEnumerable<ItemStack> Stacks()
        {
            foreach (var e in _entries.Values) if (e.Count > 0) yield return new ItemStack(e.Item, e.Count, e.Variant);
        }

        public bool Add(ItemId id, int amount, string variant = "")
        {
            if (id.IsEmpty || amount <= 0) return false;
            var key = Key(id, variant);
            if (!_entries.TryGetValue(key, out var e)) _entries[key] = e = new Entry { Item = id, Variant = variant ?? string.Empty };
            e.Count += amount;
            Changed?.Invoke(id, amount);
            return true;
        }

        public bool HasAll(IReadOnlyList<ItemStack> needs) => TryGroup(needs, out var g) && CanCover(g, useAvailable: true);

        /// <summary>Tiêu hao trực tiếp (đã đủ, không qua mẻ). Tất cả hoặc không; chỉ dùng phần KHÔNG bị giữ chỗ.</summary>
        public bool TryConsume(IReadOnlyList<ItemStack> needs)
        {
            if (!TryGroup(needs, out var g) || !CanCover(g, useAvailable: true)) return false;
            foreach (var kv in g) { var e = _entries[kv.Key]; e.Count -= kv.Value.amount; Changed?.Invoke(e.Item, -kv.Value.amount); }
            return true;
        }

        /// <summary>Giữ chỗ cho một mẻ: tất cả hoặc không; chỉ giữ được phần còn rảnh.</summary>
        public bool TryReserve(IReadOnlyList<ItemStack> needs)
        {
            if (!TryGroup(needs, out var g) || !CanCover(g, useAvailable: true)) return false;
            foreach (var kv in g) _entries[kv.Key].Reserved += kv.Value.amount;
            return true;
        }

        /// <summary>Hủy giữ chỗ (hủy mẻ): vật tư trở lại rảnh, không mất.</summary>
        public bool Release(IReadOnlyList<ItemStack> needs)
        {
            if (!TryGroup(needs, out var g) || !CanCover(g, useAvailable: false, reservedOnly: true)) return false;
            foreach (var kv in g) _entries[kv.Key].Reserved -= kv.Value.amount;
            return true;
        }

        /// <summary>Chốt giữ chỗ (mẻ chạy xong/bắt đầu tiêu): trừ khỏi cả Count và Reserved.</summary>
        public bool Commit(IReadOnlyList<ItemStack> needs)
        {
            if (!TryGroup(needs, out var g) || !CanCover(g, useAvailable: false, reservedOnly: true)) return false;
            foreach (var kv in g) { var e = _entries[kv.Key]; e.Reserved -= kv.Value.amount; e.Count -= kv.Value.amount; Changed?.Invoke(e.Item, -kv.Value.amount); }
            return true;
        }

        // Gom các khoản trùng khóa; từ chối khoản không hợp lệ (số ≤ 0).
        static bool TryGroup(IReadOnlyList<ItemStack> needs, out Dictionary<string, (ItemId item, string variant, int amount)> g)
        {
            g = new Dictionary<string, (ItemId, string, int)>(StringComparer.Ordinal);
            if (needs == null) return false;
            for (int i = 0; i < needs.Count; i++)
            {
                var n = needs[i];
                if (n.Item.IsEmpty || n.Amount <= 0) return false;
                var k = Key(n.Item, n.Variant);
                g[k] = g.TryGetValue(k, out var cur) ? (cur.item, cur.variant, cur.amount + n.Amount) : (n.Item, n.Variant, n.Amount);
            }
            return g.Count > 0;
        }

        bool CanCover(Dictionary<string, (ItemId item, string variant, int amount)> g, bool useAvailable, bool reservedOnly = false)
        {
            foreach (var kv in g)
            {
                if (!_entries.TryGetValue(kv.Key, out var e)) return false;
                int have = reservedOnly ? e.Reserved : (useAvailable ? e.Count - e.Reserved : e.Count);
                if (have < kv.Value.amount) return false;
            }
            return true;
        }

        // ---- Save ----
        public List<InventoryEntryDto> Snapshot()
        {
            var list = new List<InventoryEntryDto>();
            foreach (var e in _entries.Values)
                if (e.Count > 0) list.Add(new InventoryEntryDto { Id = e.Item.Value, Variant = e.Variant, Count = e.Count, Reserved = e.Reserved });
            list.Sort((a, b) => string.CompareOrdinal(a.Id + "|" + a.Variant, b.Id + "|" + b.Variant));   // thứ tự ổn định
            return list;
        }

        public void Restore(IEnumerable<InventoryEntryDto> dtos)
        {
            _entries.Clear();
            if (dtos == null) return;
            foreach (var d in dtos)
            {
                if (d == null || string.IsNullOrEmpty(d.Id) || d.Count <= 0) continue;     // bỏ dòng hỏng, không làm hỏng cả save
                var item = new ItemId(d.Id);
                var key = Key(item, d.Variant);
                if (!_entries.TryGetValue(key, out var e)) _entries[key] = e = new Entry { Item = item, Variant = d.Variant ?? string.Empty };
                e.Count += d.Count;
                e.Reserved = Math.Min(e.Count, e.Reserved + Math.Max(0, d.Reserved));
            }
        }
    }

    /// <summary>Nối sự kiện nhặt → túi đồ (S6.1). Idempotent nhờ cờ Picked_* nằm trong WorldState được lưu cùng túi đồ.</summary>
    public sealed class InventoryPickupBinder : IDisposable
    {
        readonly IDisposable _sub;
        public InventoryPickupBinder(EventBus bus, Inventory inventory)
        {
            _sub = bus.Subscribe<PickupCollected>(e => inventory.Add(e.Item, e.Amount, e.Variant));
        }
        public void Dispose() => _sub?.Dispose();
    }
}
