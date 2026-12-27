using System;
using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>Cờ nhận đồ từ NPC. Hội thoại bật cờ một lần, <see cref="GiftBinder"/> trao đồ đúng một lần.</summary>
    public static class GiftFlags
    {
        public static readonly FlagId Alloy = new FlagId("Gift_Alloy");
        public static readonly FlagId Switches = new FlagId("Gift_Switches");
        public static readonly FlagId Oil = new FlagId("Gift_Oil");
        /// <summary>Đang có đủ hai quả phát sáng: mở lựa chọn đổi dầu. Tính lại mỗi khi túi đồ đổi.</summary>
        public static readonly FlagId HasTwoFruits = new FlagId("Has_TwoFruits");
    }

    /// <summary>
    /// Felix cho hợp kim (Q01), công tắc và hợp chất (Q02), đổi quả phát sáng lấy dầu; Nolan lấy chip hộ (GDD v3.4 §3.3, §8.2). Cờ và túi đồ lưu cùng nhau nên nạp lại
    /// không nhận trùng.
    /// </summary>
    public sealed class GiftBinder : IDisposable
    {
        const int FruitsPerOil = 2;
        static readonly ItemId Fruit = new ItemId("AUX01");

        readonly WorldState _world;
        readonly Inventory _inventory;
        readonly IDisposable[] _subs;

        public GiftBinder(EventBus bus, WorldState world, Inventory inventory)
        {
            _world = world; _inventory = inventory;
            _subs = new[]
            {
                bus.Subscribe<FlagChanged>(e => { if (e.Value) Give(e.Flag); }),
                bus.Subscribe<InventoryChanged>(_ => RefreshFruits()),
            };
        }

        void Give(FlagId flag)
        {
            // Q01/Q02 xong thì Felix trao quà (GDD v3.4 §3.3): cờ nhiệm vụ là gốc, cờ quà đánh dấu đã nhận.
            if (flag == VillageFlags.Q01Done) _world.Set(GiftFlags.Alloy);
            else if (flag == VillageFlags.Q02Done) _world.Set(GiftFlags.Switches);
            else if (flag == VillageFlags.NolanFetchedChip)
            {
                // Nolan vào kho lấy chip và mang BOOK02 ra; con chip trong kho coi như đã lấy (§3.3, §5.2).
                if (_world.Set(VillageFlags.ShedChipPicked)) _inventory.Add(new ItemId("COM04"), 1);
                _world.Set(new FlagId("Book_BOOK02"));
            }
            else if (flag == GiftFlags.Alloy) _inventory.Add(new ItemId("MAT01"), 1);
            else if (flag == GiftFlags.Switches)
            {
                _inventory.Add(new ItemId("COM03"), 2);
                _inventory.Add(new ItemId("CON01"), 1);
            }
            else if (flag == GiftFlags.Oil)
            {
                if (_inventory.TryConsume(new[] { new ItemStack(Fruit, FruitsPerOil) })) _inventory.Add(new ItemId("CON02"), 1);
                else _world.Clear(GiftFlags.Oil);   // không đủ quả thì không tính là đã đổi
            }
        }

        void RefreshFruits()
        {
            if (_inventory.Available(Fruit) >= FruitsPerOil) _world.Set(GiftFlags.HasTwoFruits);
            else _world.Clear(GiftFlags.HasTwoFruits);
        }

        public void Dispose() { foreach (var s in _subs) s.Dispose(); }
    }
}
