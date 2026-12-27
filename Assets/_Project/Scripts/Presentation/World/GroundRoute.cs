using System.Collections.Generic;
using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.World
{
    /// <summary>
    /// Tìm đường đi bộ trên lưới nửa mét, dò thẳng bằng collider trong khu nên vòng qua nhà, cây, lan can. Chạy từng ít một mỗi khung hình
    /// (<see cref="Step"/>) để không gây khựng. Chỉ dùng cho mũi tên chỉ đường, không lái nhân vật.
    /// </summary>
    public sealed class GroundRoute
    {
        const float Cell = 0.5f, Radius = 0.28f, MaxStep = 0.32f;
        const int MaxVisited = 16000;

        struct Node { public float Cost; public Vector2Int From; public bool Closed; }

        readonly Dictionary<Vector2Int, float> _ground = new Dictionary<Vector2Int, float>();   // NaN = không đứng được
        readonly Dictionary<Vector2Int, Node> _nodes = new Dictionary<Vector2Int, Node>();
        readonly List<(float f, Vector2Int c)> _heap = new List<(float, Vector2Int)>();
        Vector2Int _start, _goal, _best;
        float _reach, _bestLeft;
        int _mask;

        public bool Running { get; private set; }
        /// <summary>Đường vừa tìm xong, từ chỗ xuất phát tới sát đích.</summary>
        public readonly List<Vector3> Points = new List<Vector3>();

        static Vector2Int At(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
        static Vector3 Pos(Vector2Int c, float y = 0f) => new Vector3(c.x * Cell, y, c.y * Cell);

        public void Begin(Vector3 from, Vector3 to, float reach)
        {
            _mask = LayerMask.GetMask(GameLayers.WorldGeometry, "Default");
            _ground.Clear(); _nodes.Clear(); _heap.Clear();
            _start = At(from); _goal = At(to); _reach = reach / Cell;
            // Đang đứng sát tường thì ô này vẫn tính là đi được.
            _ground[_start] = Physics.Raycast(from + Vector3.up * 0.3f, Vector3.down, out var floor, 2f, _mask, QueryTriggerInteraction.Ignore) ? floor.point.y : 0f;
            _nodes[_start] = new Node { Cost = 0f, From = _start };
            _best = _start; _bestLeft = Left(_start);
            Push(_bestLeft, _start);
            Running = true;
        }

        float Left(Vector2Int c) => Vector2Int.Distance(c, _goal);

        /// <summary>Tìm tiếp; trả về true ở lần tìm xong.</summary>
        public bool Step(int budget)
        {
            if (!Running) return false;
            while (budget-- > 0)
            {
                if (_heap.Count == 0 || _nodes.Count > MaxVisited) return Finish(_best);   // không tới sát được: dẫn tới chỗ gần nhất
                var c = Pop();
                var node = _nodes[c];
                if (node.Closed) continue;
                node.Closed = true; _nodes[c] = node;
                float left = Left(c);
                if (left < _bestLeft) { _bestLeft = left; _best = c; }
                if (left <= _reach) return Finish(c);
                float y = Ground(c);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        var n = new Vector2Int(c.x + dx, c.y + dz);
                        if (!Open(n, y)) continue;
                        if (dx != 0 && dz != 0 && (!Open(new Vector2Int(c.x + dx, c.y), y) || !Open(new Vector2Int(c.x, c.y + dz), y))) continue;
                        float cost = node.Cost + (dx != 0 && dz != 0 ? 1.4142f : 1f);
                        if (_nodes.TryGetValue(n, out var old) && (old.Closed || old.Cost <= cost)) continue;
                        _nodes[n] = new Node { Cost = cost, From = c };
                        Push(cost + Left(n), n);
                    }
            }
            return false;
        }

        bool Open(Vector2Int c, float fromY) { float y = Ground(c); return !float.IsNaN(y) && Mathf.Abs(y - fromY) <= MaxStep; }

        float Ground(Vector2Int c)
        {
            if (_ground.TryGetValue(c, out float y)) return y;
            y = float.NaN;
            var p = Pos(c, 1.2f);
            if (Physics.Raycast(p, Vector3.down, out var hit, 1.5f, _mask, QueryTriggerInteraction.Ignore) && hit.point.y <= 0.6f && hit.normal.y >= 0.65f)
            {
                // Bỏ phần thấp hơn một bậc chân: nhân vật tự bước lên được.
                var low = hit.point + Vector3.up * (MaxStep + Radius); var high = hit.point + Vector3.up * (1.02f - Radius);
                if (!Physics.CheckCapsule(low, high, Radius, _mask, QueryTriggerInteraction.Ignore)) y = hit.point.y;
            }
            _ground[c] = y;
            return y;
        }

        bool Finish(Vector2Int end)
        {
            Running = false;
            var cells = new List<Vector2Int>();
            for (var c = end; ; c = _nodes[c].From) { cells.Add(c); if (c == _start) break; }
            cells.Reverse();
            Points.Clear();
            Points.Add(Pos(cells[0]));
            int i = 0;
            while (i < cells.Count - 1)
            {
                int j = i + 1;
                while (j + 1 < cells.Count && Straight(cells[i], cells[j + 1])) j++;
                Points.Add(Pos(cells[j])); i = j;
            }
            return true;
        }

        bool Straight(Vector2Int a, Vector2Int b)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector2Int.Distance(a, b) * 2f));
            float y = Ground(a);
            for (int i = 1; i <= n; i++)
            {
                var c = Vector2Int.RoundToInt(Vector2.Lerp(a, b, (float)i / n));
                if (!Open(c, y)) return false;
                y = Ground(c);
            }
            return true;
        }

        void Push(float f, Vector2Int c)
        {
            _heap.Add((f, c));
            int i = _heap.Count - 1;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (_heap[up].f <= _heap[i].f) break;
                (_heap[up], _heap[i]) = (_heap[i], _heap[up]); i = up;
            }
        }

        Vector2Int Pop()
        {
            var top = _heap[0].c;
            int last = _heap.Count - 1;
            _heap[0] = _heap[last]; _heap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int l = i * 2 + 1, r = l + 1, m = i;
                if (l < last && _heap[l].f < _heap[m].f) m = l;
                if (r < last && _heap[r].f < _heap[m].f) m = r;
                if (m == i) return top;
                (_heap[m], _heap[i]) = (_heap[i], _heap[m]); i = m;
            }
        }
    }
}
