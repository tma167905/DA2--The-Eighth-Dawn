namespace SevenDays.Core
{
    /// <summary>M06 (GDD §6.10): cảm biến tương thích, dung sai lấy nét R23, đích tần số/pha R24.</summary>
    public static class NavigationRules
    {
        /// <summary>Cờ WorldState: R22 đã lắp thấu kính gia công kỹ (CRA06).</summary>
        public const string FineLensFlag = "M06_FineLens";

        public static bool SensorCompatible(int band, char port) => band >= 40 && band <= 60 && port == 'N';

        public const int AlignTolerance = 5;
        public static int FocusTolerance(bool fineLens) => fineLens ? 10 : 5;
        public static bool Aimed(int h, int v, int targetH, int targetV)
            => System.Math.Abs(h - targetH) <= AlignTolerance && System.Math.Abs(v - targetV) <= AlignTolerance;
        public static bool Focused(int f, int target, bool fineLens) => System.Math.Abs(f - target) <= FocusTolerance(fineLens);

        static int Mod(int a, int n) => ((a % n) + n) % n;

        /// <summary>Vị trí đúng trên thang 0–100 cho trục 0 = ngang, 1 = dọc, 2 = nét (30–70, theo seed).</summary>
        public static int AimTarget(int seed, int axis) => 30 + Mod(seed / (1 + axis * 41) + axis * 13, 41);
        /// <summary>Giá trị ban đầu luôn lệch xa đích.</summary>
        public static int AimStart(int target) => target >= 50 ? 10 : 90;

        public const int MinFrequency = 20, MaxFrequency = 60, FrequencyStep = 5, PhaseStep = 30;
        public static int TargetFrequency(int seed) => 25 + FrequencyStep * Mod(seed, 7);
        public static int TargetPhase(int seed) => PhaseStep * (1 + Mod(seed / 7, 11));
        public static bool InSync(int frequency, int phase, int seed) => frequency == TargetFrequency(seed) && phase == TargetPhase(seed);
    }
}
