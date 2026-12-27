using System;
using System.Collections.ObjectModel;

namespace SevenDays.Core
{
    /// <summary>Cờ về lõi năng lượng đã chọn/lắp; R08 đọc để nới dung sai (GDD §3.8, §6.8).</summary>
    public static class CoreFlags
    {
        public const string SampleE = "CoreSample_E";   // chọn mẫu E thay vì B
        public const string FineCore = "CoreFine";      // lắp CRA05 gia công kỹ
        public const string Com01B = "M03_Com01B";      // R12 lắp COM01-B (R12 chưa có thao tác)
    }

    /// <summary>R06 (GDD v3.4 §3.3): bốn mẫu đá ở bãi đá A01 (A, B, D, E); đạt khi năng lượng 70–90 và ổn định ≥80, tức B hoặc E.</summary>
    public static class CrystalSamples
    {
        public readonly struct Sample
        {
            public readonly string Name; public readonly int Energy, Stability, Frequency;
            public Sample(string name, int energy, int stability, int frequency) { Name = name; Energy = energy; Stability = stability; Frequency = frequency; }
            public bool Qualifies => Energy >= MinEnergy && Energy <= MaxEnergy && Stability >= MinStability;
        }

        public const int MinEnergy = 70, MaxEnergy = 90, MinStability = 80;

        public static readonly ReadOnlyCollection<Sample> All = Array.AsReadOnly(new[]
        {
            new Sample("A", 95, 40, 30), new Sample("B", 82, 88, 45), new Sample("D", 100, 65, 50), new Sample("E", 74, 96, 55),
        });

        public static bool TryGet(string name, out Sample sample)
        {
            foreach (var s in All) if (s.Name == name) { sample = s; return true; }
            sample = default; return false;
        }

        /// <summary>Lý do bàn đo từ chối mẫu; rỗng nếu đạt.</summary>
        public static string Rejection(Sample s)
        {
            if (s.Energy < MinEnergy || s.Energy > MaxEnergy) return $"NĂNG LƯỢNG {s.Energy} NGOÀI {MinEnergy}–{MaxEnergy}";
            return s.Stability < MinStability ? $"ỔN ĐỊNH {s.Stability} DƯỚI {MinStability}" : string.Empty;
        }
    }

    /// <summary>R08 (GDD §6.8): hai núm P (công suất) và K (điều tiết), bước 5.</summary>
    public static class CalibrationRules
    {
        public const int PMin = 70, PMax = 85, KMin = 0, KMax = 100, Step = 5;
        public const int PRequired = 75, PCapped = 80;
        public const float HMin = 46f, HMax = 52f, SMin = 85f;
        public const float RunSeconds = 5f;

        public static int MaxPower(bool sampleE, bool com01B) => sampleE || com01B ? PCapped : PMax;
        public static float Heat(int p, int k) => 20f + 0.8f * p - 0.4f * k;

        public static float Stability(int p, int k, bool sampleE, bool fineCore, bool com01B)
        {
            float b = (sampleE ? 5f : 0f) + (fineCore ? 5f : 0f);
            float off = Math.Max(0f, Math.Abs(k - (65 + 2 * (p - 75))) - b);
            return Math.Min(100f, 100f - 2f * off - 0.5f * Math.Abs(p - 75) + (com01B ? 5f : 0f));
        }

        public static bool Passes(int p, int k, bool sampleE, bool fineCore, bool com01B)
        {
            float h = Heat(p, k);
            return p >= PRequired && p <= MaxPower(sampleE, com01B) && h >= HMin - 0.001f && h <= HMax + 0.001f
                   && Stability(p, k, sampleE, fineCore, com01B) >= SMin - 0.001f;
        }
    }
}
