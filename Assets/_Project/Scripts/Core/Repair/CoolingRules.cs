namespace SevenDays.Core
{
    /// <summary>M04 (GDD §6.7): bơm tương thích và mô hình hai van của R16.</summary>
    public static class CoolingRules
    {
        public const int MaxValve = 3, MinLevel = 60, MaxLevel = 80;
        public const string PumpVariantB = "B";
        /// <summary>Cờ WorldState: R15 đã lắp bơm thay thế COM02-B.</summary>
        public const string Com02BFlag = "M04_Com02B";

        public static bool PumpCompatible(int flow, char port) => flow >= 60 && flow <= 80 && port == 'K';

        public static int Level(int fill, int drain) => 50 + 15 * (fill - drain);
        public static int Flow(int fill, int drain) => 20 * (fill + drain);
        public static int MinFlow(bool pumpB) => pumpB ? 40 : 55;
        public static int MaxFlow(bool pumpB) => pumpB ? 80 : 65;
        /// <summary>Thời gian phản hồi (giây hoạt động).</summary>
        public static float ResponseSeconds(bool pumpB) => pumpB ? 6f : 5f;

        public static bool InRange(int level, int flow, bool pumpB)
            => level >= MinLevel && level <= MaxLevel && flow >= MinFlow(pumpB) && flow <= MaxFlow(pumpB);
    }
}
