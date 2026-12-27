using System;

namespace SevenDays.Core
{
    /// <summary>Chất lượng gia công của thành phẩm (biến thể trong túi đồ): "" = chuẩn, <see cref="Fine"/> = gia công kỹ.</summary>
    public static class CraftQuality { public const string Fine = "K"; }

    /// <summary>R01 (D-021): sai lệch vị trí tối đa 5 cm (tấm chuẩn) hoặc 10 cm (tấm gia công kỹ); 1 unit = 1 m.</summary>
    public static class PlateRules
    {
        public const float StandardToleranceCm = 5f, FineToleranceCm = 10f;
        public const float CmPerUnit = 100f;
        public const int ScrewCount = 4, AllScrews = (1 << ScrewCount) - 1;

        public static float ErrorCm(float dx, float dy) => (float)Math.Sqrt(dx * dx + dy * dy) * CmPerUnit;
        public static bool Within(float dx, float dy, float toleranceCm = StandardToleranceCm) => ErrorCm(dx, dy) <= toleranceCm + 0.001f;
    }

    /// <summary>R02: đường nứt chia đoạn; hàn phủ từ 90 % chiều dài là đạt (GDD v3.4 §5.4). Lưu dạng bitmask.</summary>
    public sealed class WeldTrack
    {
        public int Count { get; }
        public int Mask { get; private set; }
        public WeldTrack(int count, int mask = 0) { Count = Math.Max(1, Math.Min(30, count)); Mask = mask & ((1 << Count) - 1); }

        public bool IsWelded(int i) => i >= 0 && i < Count && (Mask & (1 << i)) != 0;

        /// <summary>Trả true nếu đoạn này vừa được hàn mới.</summary>
        public bool Weld(int i)
        {
            if (i < 0 || i >= Count || IsWelded(i)) return false;
            Mask |= 1 << i;
            return true;
        }

        public int Welded { get { int n = 0; for (int i = 0; i < Count; i++) if (IsWelded(i)) n++; return n; } }
        public int CoveragePercent => Welded * 100 / Count;
        public bool Full => Welded == Count;
        public const int PassPercent = 90;
        public bool Passed => Welded * 100 >= Count * PassPercent;
    }

    /// <summary>
    /// R04 (D-021): 5 vị trí, đúng 3 vị trí có chuyển động quay (bit 0–2: hai trục bánh răng + ổ trục vòng quay),
    /// sai 2 vị trí (vỏ bảo vệ, bu lông). Seed chỉ đảo chỗ trên bảng và chọn chiều quay.
    /// </summary>
    public static class LubeRules
    {
        public const int PointCount = 5, CorrectCount = 3;
        public const int CorrectMask = 0b00111;
        public enum Result { Ok, Jammed, WrongDirection }

        // Rót dầu (GDD v3.4 §5.4): giữ để rót, thả trong vạch 80–100 %; quá vạch thì tràn, lau 1 giây rồi rót lại.
        public const float FillSeconds = 2.5f, MinFill = 0.8f, WipeSeconds = 1f;
        /// <summary>Chạy thử đúng chiều đủ 5 giây; sai chiều thì máy tự dừng sau 2 giây.</summary>
        public const float RunSeconds = 5f, WrongRunSeconds = 2f;
        public static bool Spills(float level) => level > 1f;
        public static bool Filled(float level) => level >= MinFill && level <= 1f;

        public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> PartNames =
            Array.AsReadOnly(new[] { "Trục bánh răng 1", "Trục bánh răng 2", "Ổ trục vòng quay", "Tấm vỏ bảo vệ", "Bu lông cố định" });

        /// <summary>Chiều quay đúng luôn là ngược chiều kim đồng hồ (GDD v3.4 §5.4, R04).</summary>
        public static bool Clockwise(int seed) => false;

        /// <summary>Chỗ đặt (0–4) trên bảng của bộ phận <paramref name="part"/>; mỗi seed là một phép xoay + đảo, không trùng.</summary>
        public static int Slot(int seed, int part)
        {
            int rot = Mod(seed, PointCount);
            return Mod(Mod(seed / PointCount, 2) == 0 ? part + rot : rot - part, PointCount);
        }

        public static Result Evaluate(int oiledMask, bool clockwise, int seed)
        {
            if (oiledMask != CorrectMask) return Result.Jammed;
            return clockwise == Clockwise(seed) ? Result.Ok : Result.WrongDirection;
        }

        static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
    }
}
