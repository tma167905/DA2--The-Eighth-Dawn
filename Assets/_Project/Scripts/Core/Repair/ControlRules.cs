namespace SevenDays.Core
{
    /// <summary>M05 (GDD §6.9): chip tương thích, bộ quy tắc công tắc R19, núm và ký hiệu R20.</summary>
    public static class ControlRules
    {
        public const string ChipVariantB = "B";
        /// <summary>Cờ WorldState: R18 đã lắp chip thay thế COM04-B.</summary>
        public const string Com04BFlag = "M05_Com04B";
        public const string Protocol = "C2";
        public static bool ChipCompatible(string protocol, bool burnt) => !burnt && protocol == Protocol;

        public const int SwitchCount = 6;

        /// <summary>Công tắc E bị chập (GDD v3.4 §5.8): bật lên là cả sáu công tắc tự gạt xuống.</summary>
        public const int ShortedSwitch = 4;
        public const int RuleCount = 5;

        /// <summary>
        /// R19, năm luật trong BOOK02 (GDD v3.4 §5.8), bit 0..5 = A..F: 1. A bật; 2. B và C khác trạng thái; 3. D giống B; 4. F giống A;
        /// 5. đúng bốn công tắc bật. Trả số thứ tự của luật đầu tiên bị vi phạm, 0 nếu thỏa hết.
        /// </summary>
        public static int FirstBrokenRule(int mask)
        {
            bool a = (mask & 1) != 0, b = (mask & 2) != 0, c = (mask & 4) != 0, d = (mask & 8) != 0, f = (mask & 32) != 0;
            int on = 0;
            for (int i = 0; i < SwitchCount; i++) if ((mask & (1 << i)) != 0) on++;
            if (!a) return 1;
            if (b == c) return 2;
            if (d != b) return 3;
            if (f != a) return 4;
            return on == 4 ? 0 : 5;
        }

        /// <summary>Bật công tắc chập thì mọi công tắc về tắt; còn lại giữ nguyên.</summary>
        public static int Toggle(int mask, int index)
        {
            mask ^= 1 << index;
            return index == ShortedSwitch && (mask & (1 << ShortedSwitch)) != 0 ? 0 : mask;
        }

        /// <summary>Đạt khi thỏa cả năm luật mà E vẫn tắt: chỉ A, B, D, F bật. Nghiệm A C E F thỏa luật nhưng không giữ được vì E chập.</summary>
        public static bool LogicSatisfied(int mask) => FirstBrokenRule(mask) == 0 && (mask & (1 << ShortedSwitch)) == 0;

        public const int KnobTarget = 50;
        public static int KnobTolerance(bool chipB) => chipB ? 10 : 5;
        public static bool KnobWithin(int value, bool chipB) => System.Math.Abs(value - KnobTarget) <= KnobTolerance(chipB);
        /// <summary>Báo núm lệch về phía nào (GDD v3.4 §5.5); rỗng nếu núm đã đúng.</summary>
        public static string VoltageError(int value, bool chipB)
            => KnobWithin(value, chipB) ? string.Empty : value < KnobTarget ? "ĐIỆN ÁP THẤP" : "ĐIỆN ÁP CAO";

        public static float TestSeconds(bool chipB) => chipB ? 7f : 5f;

        /// <summary>Ký hiệu: 0 = △, 1 = ○, 2 = □. ○ sau △, □ sau ○.</summary>
        public static bool SymbolsCorrect(string sequence) => sequence == "012";
    }
}
