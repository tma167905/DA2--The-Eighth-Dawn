using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace SevenDays.Core
{
    /// <summary>
    /// R11 (D-023): lưới 5×4, ba cặp cổng cùng ký hiệu, ba ô cháy. Nối từng cặp qua ô kề nhau, các đường không chung ô
    /// (không giao). Sơ đồ có đúng một lời giải (kiểm bằng test).
    /// </summary>
    public static class FlowBoard
    {
        public const int Width = 5, Height = 4, Cells = Width * Height, PairCount = 3;
        public static readonly ReadOnlyCollection<int> Blocked = Array.AsReadOnly(new[] { 4, 6, 7 });
        /// <summary>Cổng của cặp i là Ends[2i] và Ends[2i+1].</summary>
        public static readonly ReadOnlyCollection<int> Ends = Array.AsReadOnly(new[] { 11, 19, 14, 8, 17, 3 });

        public static bool Adjacent(int a, int b)
            => a >= 0 && b >= 0 && a < Cells && b < Cells && Math.Abs(a % Width - b % Width) + Math.Abs(a / Width - b / Width) == 1;

        public static int PairAt(int cell) { int i = Ends.IndexOf(cell); return i < 0 ? -1 : i / 2; }

        /// <summary>Đường đi hợp lệ của cặp: nối đúng hai cổng, ô kề nhau, không lặp, không qua ô cháy/cổng khác.</summary>
        public static bool Connected(int pair, IReadOnlyList<int> path)
        {
            if (path == null || path.Count < 2) return false;
            int a = Ends[pair * 2], b = Ends[pair * 2 + 1], first = path[0], last = path[path.Count - 1];
            if (!((first == a && last == b) || (first == b && last == a))) return false;
            var seen = new HashSet<int>();
            for (int i = 0; i < path.Count; i++)
            {
                if (Blocked.Contains(path[i]) || !seen.Add(path[i])) return false;
                if (i > 0 && !Adjacent(path[i - 1], path[i])) return false;
                if (i > 0 && i < path.Count - 1 && PairAt(path[i]) >= 0) return false;
            }
            return true;
        }

        public static bool Solved(IReadOnlyList<List<int>> paths)
        {
            var used = new HashSet<int>();
            for (int p = 0; p < PairCount; p++)
            {
                if (!Connected(p, paths[p])) return false;
                foreach (var c in paths[p]) if (!used.Add(c)) return false;
            }
            return true;
        }
    }

    /// <summary>R12 (GDD §4.1): cầu chì tương thích chịu tải 4–6 đơn vị và không cháy.</summary>
    public static class FuseRules
    {
        public const int MinLoad = 4, MaxLoad = 6;
        public const string VariantB = "B";
        public static bool Compatible(int load, bool burnt) => !burnt && load >= MinLoad && load <= MaxLoad;
    }
}
