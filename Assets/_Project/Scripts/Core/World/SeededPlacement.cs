using System;

namespace SevenDays.Core
{
    /// <summary>
    /// Seed vị trí vật phẩm của một lượt chơi (GDD §3.5). Sinh một lần khi chơi mới, lưu trong save (S5.7), không đổi khi tải lại.
    /// </summary>
    public sealed class PlacementSeed
    {
        public int Value { get; private set; }
        public PlacementSeed(int value) { Value = value; }
        public void Restore(int value) { Value = value; }
        public static PlacementSeed NewRandom() => new PlacementSeed(Guid.NewGuid().GetHashCode());
    }

    /// <summary>
    /// Chọn 1 trong N ứng viên cho mỗi nhóm bằng hàm băm (seed, khóa nhóm) — không giữ trạng thái RNG, nên
    /// ổn định qua tải lại/Continue, không phụ thuộc thứ tự nạp map và không lặp lại dãy RNG (GDD §3.5, §11.5).
    /// </summary>
    public static class SeededPlacement
    {
        public static int Choose(int seed, string groupKey, int candidateCount)
        {
            if (candidateCount <= 0) return -1;
            if (candidateCount == 1) return 0;
            uint h = Hash(seed, groupKey ?? string.Empty);
            return (int)(h % (uint)candidateCount);
        }

        // FNV-1a trên khóa, trộn seed rồi avalanche kiểu murmur3 (xác định, không phụ thuộc nền tảng/string.GetHashCode).
        static uint Hash(int seed, string key)
        {
            uint h = 2166136261u;
            for (int i = 0; i < key.Length; i++) { h ^= key[i]; h *= 16777619u; }
            h ^= (uint)seed * 0x9E3779B1u;
            h ^= h >> 16; h *= 0x85EBCA6Bu;
            h ^= h >> 13; h *= 0xC2B2AE35u;
            h ^= h >> 16;
            return h;
        }
    }
}
