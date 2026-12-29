using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>
    /// Gia công ở căn cứ (GDD v3.4 §5.7). Mỗi công thức có bản chuẩn 30 giây và bản kỹ 90 giây đồng hồ game; bản kỹ nới dung sai khi lắp.
    /// Lõi CRA05 mài ngay trong việc R06 nên không nằm ở đây.
    /// </summary>
    public static class CraftRules
    {
        public const float StandardSeconds = 30f, FineSeconds = 90f;

        public readonly struct Recipe
        {
            public readonly string Output, Name, Input, Task;
            public readonly int Amount;
            public readonly bool Fine;
            public Recipe(string output, string name, string input, int amount, bool fine, string task) { Output = output; Name = name; Input = input; Amount = amount; Fine = fine; Task = task; }
            public float Seconds => Fine ? FineSeconds : StandardSeconds;
        }

        public static readonly ReadOnlyCollection<Recipe> All = Array.AsReadOnly(new[]
        {
            new Recipe("CRA02", "Bánh răng", "MAT01", 1, false, "R03"),
            new Recipe("CRA02", "Bánh răng, làm kỹ", "MAT01", 1, true, "R03"),
            new Recipe("CRA01", "Tấm kết cấu", "MAT01", 2, false, "R01"),
            new Recipe("CRA01", "Tấm kết cấu, làm kỹ", "MAT01", 2, true, "R01"),
        });

        /// <summary>Đã có thành phẩm hoặc đã lắp xong thì không làm thêm: hợp kim chỉ vừa đủ, làm thừa là kẹt game.</summary>
        public static bool IsNeeded(Inventory inventory, WorldState world, Recipe r)
            => inventory.TotalCount(new ItemId(r.Output)) == 0 && !world.IsSet(new FlagId(r.Task + "Completed"));

        /// <summary>Số tấm người chơi tưởng là dùng được: kể cả tấm sai của Felix đang mang theo (<see cref="AlloyTrial"/>).</summary>
        public static int Plates(Inventory inventory, WorldState world) => inventory.Available(new ItemId("MAT01")) + (AlloyTrial.IsCarrying(world) ? 1 : 0);

        public static bool HasMaterial(Inventory inventory, WorldState world, Recipe r) => Plates(inventory, world) >= r.Amount;

        /// <summary>Đang mang tấm sai mà bắt tay vào làm thì tấm đó hỏng trước, hợp kim tốt còn nguyên. Trả về số thứ tự tấm hỏng, -1 nếu không có.</summary>
        public static int TrySpoil(Inventory inventory, WorldState world, Recipe r)
            => IsNeeded(inventory, world, r) && HasMaterial(inventory, world, r) ? AlloyTrial.Spoil(world) : -1;

        /// <summary>Trừ nguyên liệu và nhận thành phẩm; thiếu thì không đổi gì.</summary>
        public static bool TryCraft(Inventory inventory, WorldState world, Recipe r)
        {
            if (!IsNeeded(inventory, world, r) || !inventory.TryConsume(new List<ItemStack> { new ItemStack(new ItemId(r.Input), r.Amount) })) return false;
            return inventory.Add(new ItemId(r.Output), 1, r.Fine ? CraftQuality.Fine : "");
        }
    }

    /// <summary>Bảng chọn ở bàn gia công (UI chỉ đọc).</summary>
    public sealed class CraftMenuState
    {
        public bool Visible;
        public string Body = string.Empty;
        /// <summary>Rỗng = bàn gia công. Có chữ = bảng khác dùng chung khung (bàn mẫu, hộp điều khiển của Felix): HUD vẽ Title và Body.</summary>
        public string Title = string.Empty;
    }
}
