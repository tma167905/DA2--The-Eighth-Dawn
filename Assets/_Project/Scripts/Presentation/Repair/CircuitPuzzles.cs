using System.Collections.Generic;
using System.Globalization;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;
using F = SevenDays.Presentation.Repair.FlatPart;

namespace SevenDays.Presentation.Repair
{
    static class Wires
    {
        /// <summary>Đoạn dây trang trí nối hai điểm trên mặt bảng.</summary>
        public static GameObject Segment(RepairBay b, Transform root, Vector3 a, Vector3 c, float width, Material mat)
        {
            var d = c - a;
            var go = b.Deco(root, "Wire", (a + c) * 0.5f, new Vector3(new Vector2(d.x, d.y).magnitude, width, width), mat);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return go;
        }

        /// <summary>Phần tử bấm/kéo (collider bán kính <paramref name="radius"/> m), hình do người gọi gắn làm con.</summary>
        public static GameObject Handle(RepairBay b, Transform root, string name, Vector3 pos, string kind, int index, float radius)
        {
            var go = b.MakePart(PrimitiveType.Sphere, name, root, pos, Vector3.one, null, kind, index, radius);
            go.GetComponent<MeshRenderer>().enabled = false;
            return go;
        }

        public static float Tolerance(RepairBay b, string wire)
            => b.Inv.Available(new ItemId("CRA03"), wire + CraftQuality.Fine) > 0 ? PlateRules.FineToleranceCm : PlateRules.StandardToleranceCm;
    }

    /// <summary>R09: cắt đoạn cháy → kéo hai đầu dây H vào đúng cổng → hàn hai mối → bọc dọc tuyến → Enter thử mạch.</summary>
    public sealed class R09Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R09";
        const int Wraps = 12;
        const float WeldSeconds = 0.8f;
        static readonly Vector3[] Ports = { new Vector3(-1.05f, -0.15f, 0f), new Vector3(1.05f, -0.15f, 0f) };
        static readonly Vector3[] Homes = { new Vector3(-0.6f, -0.6f, -0.05f), new Vector3(0.6f, -0.6f, -0.05f) };
        static readonly Vector3[] Route = { new Vector3(-1.05f, -0.15f, 0f), new Vector3(-0.55f, 0.3f, 0f), new Vector3(0.55f, 0.3f, 0f), new Vector3(1.05f, -0.15f, 0f) };

        readonly GameObject[] _ends = new GameObject[2], _joints = new GameObject[2], _wraps = new GameObject[Wraps], _cuts = new GameObject[2];
        readonly Vector3[] _wrapAt = new Vector3[Wraps];
        GameObject _burnt; Transform _root; WeldTrack _wrap;
        int _stage, _cutMask, _placed, _welded, _drag = -1; float _heat; bool _done, _wired; Vector3 _grab;

        public string ManualNote => "Dây H (chịu nhiệt): cắt bỏ đoạn cháy ở hai vạch, đặt đầu dây đúng tâm cổng (lệch ≤5 cm, dây kỹ ≤10 cm), hàn hai mối, rồi bọc kín dọc tuyến.";

        public void Build(RepairBay b, Transform root)
        {
            _root = root;
            _done = b.Machine.IsCompleted(Id);
            var parts = b.Machine.PuzzleState(Id).Split(',');
            int wrapMask = 0;
            if (parts.Length == 4) { int.TryParse(parts[0], out _cutMask); int.TryParse(parts[1], out _placed); int.TryParse(parts[2], out _welded); int.TryParse(parts[3], out wrapMask); }
            if (_done) { _cutMask = 3; _placed = 3; _welded = 3; wrapMask = (1 << Wraps) - 1; }
            _wrap = new WeldTrack(Wraps, wrapMask);
            _stage = _cutMask != 3 ? 0 : _placed != 3 ? 1 : _welded != 3 ? 2 : 3;

            for (int i = 0; i < 2; i++)
            {
                F.Port(root, "Port_" + i, Ports[i] + new Vector3(0f, 0f, 0.02f), 0.13f);
                b.Label(root, "CỔNG H", Ports[i] + new Vector3(0f, -0.22f, -0.1f), 0.016f);
                _ends[i] = Wires.Handle(b, root, "End_" + i, (_placed & (1 << i)) != 0 ? Ports[i] + new Vector3(0f, 0f, -0.05f) : Homes[i], "end", i, 0.14f);
                F.WireTip(_ends[i].transform, A.Accent);
                _ends[i].SetActive(_stage >= 1);
                _joints[i] = Wires.Handle(b, root, "Joint_" + i, Ports[i] + new Vector3(0f, 0f, -0.14f), "joint", i, 0.13f);
                F.Disc(_joints[i].transform, "Dot", Vector3.zero, 0.05f, (_welded & (1 << i)) != 0 ? A.Ok : A.Gold);
                _joints[i].SetActive(_stage >= 2);
            }
            if (_stage == 0)
            {
                _burnt = Wires.Segment(b, root, Ports[0], Ports[1], 0.07f, b.MatPart);
                for (int i = 0; i < 2; i++)
                {
                    _cuts[i] = Wires.Handle(b, root, "Cut_" + i, new Vector3(i == 0 ? -0.55f : 0.55f, -0.15f, -0.08f), "cut", i, 0.14f);
                    b.Deco(_cuts[i].transform, "Mark", Vector3.zero, new Vector3(0.04f, 0.24f, 0.04f), b.MatLatch);
                    _cuts[i].SetActive((_cutMask & (1 << i)) == 0);
                }
            }
            if (_stage >= 2) BuildWire(b);
            if (!_done) b.Say(Hint());
        }

        string Hint() => _stage == 0 ? "Bấm vào hai vạch để cắt đoạn dây cháy." : _stage == 1 ? "Kéo hai đầu dây H vào đúng tâm cổng."
            : _stage == 2 ? "Giữ chuột lên từng mối để hàn." : "Giữ chuột rà dọc tuyến để bọc dây, xong thì Enter thử mạch.";

        void BuildWire(RepairBay b)
        {
            if (_wired) return;
            _wired = true;
            for (int i = 0; i + 1 < Route.Length; i++) Wires.Segment(b, _root, Route[i], Route[i + 1], 0.06f, b.MatLatch);
            for (int i = 0; i < Wraps; i++)
            {
                float t = (i + 0.5f) / Wraps * 3f; int seg = Mathf.Min(2, (int)t);
                _wrapAt[i] = Vector3.Lerp(Route[seg], Route[seg + 1], t - seg) + new Vector3(0f, 0f, -0.06f);
                _wraps[i] = F.Box(_root, "Wrap_" + i, _wrapAt[i], 0.12f, 0.1f, A.Sage);
                var along = Route[seg + 1] - Route[seg];
                _wraps[i].transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
                _wraps[i].SetActive(_wrap.IsWelded(i));
            }
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _stage, _cutMask + "," + _placed + "," + _welded + "," + _wrap.Mask.ToString(CultureInfo.InvariantCulture));

        void Advance(RepairBay b, int stage) { _stage = stage; Save(b); b.Say(Hint()); }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            var hit = inp.PrimaryPressed || inp.PrimaryHeld ? b.Pick() : null;
            if (_stage == 0)
            {
                if (!inp.PrimaryPressed || hit == null || hit.kind != "cut") return;
                _cutMask |= 1 << hit.index; _cuts[hit.index].SetActive(false); Save(b);
                if (_cutMask != 3) return;
                _burnt.SetActive(false);
                foreach (var e in _ends) e.SetActive(true);
                Advance(b, 1);
            }
            else if (_stage == 1)
            {
                if (inp.PrimaryPressed && hit != null && hit.kind == "end" && (_placed & (1 << hit.index)) == 0 && b.PointerOnPlane(out var g))
                { _drag = hit.index; _grab = _ends[_drag].transform.position - g; }
                if (_drag < 0) return;
                var t = _ends[_drag].transform;
                if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
                if (!inp.PrimaryReleased) return;
                var d = t.localPosition - Ports[_drag];
                float tol = Wires.Tolerance(b, "H");
                if (PlateRules.Within(d.x, d.y, tol)) { t.localPosition = Ports[_drag] + new Vector3(0f, 0f, -0.05f); _placed |= 1 << _drag; Save(b); }
                else if (new Vector2(d.x, d.y).magnitude < 0.3f) b.Fail("Lệch " + PlateRules.ErrorCm(d.x, d.y).ToString("0") + " cm (cần ≤" + tol.ToString("0") + " cm) — kéo chỉnh tiếp.");
                else t.localPosition = Homes[_drag];
                _drag = -1;
                if (_placed != 3) return;
                foreach (var j in _joints) j.SetActive(true);
                BuildWire(b); Advance(b, 2);
            }
            else if (_stage == 2)
            {
                if (!inp.PrimaryHeld || hit == null || hit.kind != "joint" || (_welded & (1 << hit.index)) != 0) { _heat = 0f; return; }
                _heat += Time.deltaTime;
                if (_heat < WeldSeconds) return;
                _heat = 0f; _welded |= 1 << hit.index;
                A.Tint(_joints[hit.index].transform.Find("Dot").gameObject, A.Ok); b.Step(); Save(b);
                if (_welded == 3) Advance(b, 3);
            }
            else
            {
                if (!inp.PrimaryHeld || !b.PointerOnPlane(out var w)) return;
                var local = _root.InverseTransformPoint(w);
                for (int i = 0; i < Wraps; i++)
                    if (!_wrap.IsWelded(i) && Vector2.Distance(local, _wrapAt[i]) < 0.11f && _wrap.Weld(i))
                    {
                        _wraps[i].SetActive(true); Save(b);
                        if (_wrap.Full) b.Say("Đã bọc kín. Enter để thử mạch.");
                    }
            }
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (_stage < 3 || !_wrap.Full) { b.Fail("Chưa xong: " + Hint()); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Nhánh công suất cao thông mạch."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R10: kéo dây cháy ra khay → lắp hai đầu dây N vào đúng hai cổng (theo sổ tay) → Enter thử mạch.</summary>
    public sealed class R10Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R10";
        static readonly Vector3[] Ports = { new Vector3(-1.05f, 0.2f, 0f), new Vector3(-1.05f, -0.3f, 0f), new Vector3(1.05f, 0.2f, 0f), new Vector3(1.05f, -0.3f, 0f) };
        static readonly string[] Symbols = { "▲", "■", "◆", "●" };
        const int GoodPorts = 0b1001;   // ▲ và ●
        static readonly Vector3[] Homes = { new Vector3(-0.45f, -0.6f, -0.05f), new Vector3(0.45f, -0.6f, -0.05f) };
        static readonly Vector3 BurntHome = new Vector3(0f, -0.05f, -0.05f), Tray = new Vector3(0f, 0.38f, 0f);

        readonly GameObject[] _ends = new GameObject[2];
        readonly int[] _port = { -1, -1 };
        Transform _root; GameObject _burnt, _wire; bool _removed, _done; int _drag = -2; Vector3 _grab;

        public string ManualNote => "Đường cơ bản: tháo dây cháy, lắp dây N nối cổng ▲ với cổng ● (lệch tâm cổng ≤5 cm, dây kỹ ≤10 cm).";

        public void Build(RepairBay b, Transform root)
        {
            _root = root;
            _done = b.Machine.IsCompleted(Id);
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == 2) { int.TryParse(parts[0], out _port[0]); int.TryParse(parts[1], out _port[1]); }
            if (_done) { _port[0] = 0; _port[1] = 3; }
            _removed = _done || b.Machine.CurrentStep(Id) >= 1;

            for (int i = 0; i < Ports.Length; i++)
            {
                F.Port(root, "Port_" + i, Ports[i] + new Vector3(0f, 0f, 0.02f), 0.12f);
                b.Label(root, Symbols[i], Ports[i] + new Vector3(i < 2 ? -0.22f : 0.22f, 0f, -0.1f), 0.028f);
            }
            for (int i = 0; i < 2; i++)
            {
                _ends[i] = Wires.Handle(b, root, "End_" + i, _port[i] >= 0 ? Ports[_port[i]] + new Vector3(0f, 0f, -0.06f) : Homes[i], "end", i, 0.14f);
                F.WireTip(_ends[i].transform, A.Ok);
                _ends[i].SetActive(_removed);
            }
            if (!_removed)
            {
                _burnt = Wires.Handle(b, root, "Burnt", BurntHome, "burnt", 0, 0.25f);
                b.Deco(_burnt.transform, "Char", Vector3.zero, new Vector3(0.8f, 0.08f, 0.06f), b.MatPart);
                b.Deco(root, "Tray", Tray + new Vector3(0f, 0f, 0.05f), new Vector3(0.9f, 0.16f, 0.04f), b.MatTarget);
                b.Label(root, "KHAY BỎ", Tray + new Vector3(0f, 0f, -0.1f), 0.018f);
            }
            UpdateWire(b);
            if (!_done) b.Say(_removed ? "Kéo hai đầu dây N vào đúng cổng." : "Kéo dây cháy lên khay bỏ.");
        }

        void UpdateWire(RepairBay b)
        {
            if (_wire != null) Object.Destroy(_wire);
            _wire = _port[0] >= 0 && _port[1] >= 0 ? Wires.Segment(b, _root, Ports[_port[0]], Ports[_port[1]], 0.05f, b.MatDone) : null;
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _removed ? 1 : 0, _port[0] + "," + _port[1]);

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart p && b.PointerOnPlane(out var g))
            {
                if (p.kind == "burnt") { _drag = -1; _grab = _burnt.transform.position - g; }
                else if (p.kind == "end") { _drag = p.index; _grab = _ends[_drag].transform.position - g; _port[_drag] = -1; UpdateWire(b); }
            }
            if (_drag == -2) return;
            var t = _drag == -1 ? _burnt.transform : _ends[_drag].transform;
            if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
            if (!inp.PrimaryReleased) return;
            if (_drag == -1)
            {
                var off = t.localPosition - Tray;
                if (Mathf.Abs(off.x) < 0.45f && Mathf.Abs(off.y) < 0.2f)
                {
                    _removed = true; t.gameObject.SetActive(false);
                    foreach (var e in _ends) e.SetActive(true);
                    Save(b); b.Say("Đã tháo dây cháy. Kéo hai đầu dây N vào đúng cổng.");
                }
                else t.localPosition = BurntHome;
            }
            else Drop(b, _drag, t);
            _drag = -2;
        }

        void Drop(RepairBay b, int end, Transform t)
        {
            float tol = Wires.Tolerance(b, "N");
            for (int i = 0; i < Ports.Length; i++)
            {
                var d = t.localPosition - Ports[i];
                if (new Vector2(d.x, d.y).magnitude > 0.22f) continue;
                if ((GoodPorts & (1 << i)) == 0 || _port[1 - end] == i) b.Fail("Sai cổng — đối chiếu sổ tay (M).");
                else if (!PlateRules.Within(d.x, d.y, tol))
                {
                    b.Fail("Lệch " + PlateRules.ErrorCm(d.x, d.y).ToString("0") + " cm (cần ≤" + tol.ToString("0") + " cm) — kéo chỉnh tiếp.");
                    Save(b); return;   // giữ nguyên chỗ để chỉnh
                }
                else { _port[end] = i; t.localPosition = Ports[i] + new Vector3(0f, 0f, -0.06f); UpdateWire(b); Save(b); b.Say(_port[0] >= 0 && _port[1] >= 0 ? "Đã cắm đủ hai đầu. Enter để thử mạch." : "Đã cắm một đầu."); return; }
                break;
            }
            t.localPosition = Homes[end]; Save(b);
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_removed || _port[0] < 0 || _port[1] < 0) { b.Fail("Dây chưa lắp đủ hai đầu."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Đường điện cơ bản đã thông."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R11: giữ chuột kéo đường từ một cổng tới cổng cùng ký hiệu, các đường không giao nhau; Enter thử đường chính/phụ.</summary>
    public sealed class R11Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R11";
        const float Cell = 0.3f;
        static readonly string[] Symbols = { "▲", "●", "■" };

        readonly List<int>[] _paths = { new List<int>(), new List<int>(), new List<int>() };
        readonly List<GameObject> _lines = new List<GameObject>();
        Transform _root; int _active = -1; bool _done;

        public string ManualNote => "Nối mỗi cặp cổng cùng ký hiệu (▲ ● ■). Đường đi qua các ô kề nhau, không giao nhau, không qua ô cháy (✕).";

        static Vector3 Pos(int c) => new Vector3((c % FlowBoard.Width - 2) * Cell, 0.35f - (c / FlowBoard.Width) * Cell, 0f);

        public void Build(RepairBay b, Transform root)
        {
            _root = root;
            _done = b.Machine.IsCompleted(Id);
            var saved = b.Machine.PuzzleState(Id).Split(';');
            for (int p = 0; p < saved.Length && p < FlowBoard.PairCount; p++)
                foreach (var s in saved[p].Split('.')) if (int.TryParse(s, out var c)) _paths[p].Add(c);
            if (_done)
            {
                _paths[0] = new List<int> { 11, 12, 13, 18, 19 };
                _paths[1] = new List<int> { 14, 9, 8 };
                _paths[2] = new List<int> { 17, 16, 15, 10, 5, 0, 1, 2, 3 };
            }

            for (int i = 0; i < FlowBoard.Cells; i++)
            {
                var cell = Wires.Handle(b, root, "Cell_" + i, Pos(i), "cell", i, 0.13f);
                bool blocked = FlowBoard.Blocked.Contains(i);
                b.Deco(cell.transform, "Tile", new Vector3(0f, 0f, 0.05f), new Vector3(0.27f, 0.27f, 0.04f), blocked ? b.MatPart : b.MatTarget);
                int pair = FlowBoard.PairAt(i);
                if (blocked) b.Label(cell.transform, "✕", new Vector3(0f, 0f, -0.08f), 0.028f);
                else if (pair >= 0) b.Label(cell.transform, Symbols[pair], new Vector3(0f, 0f, -0.1f), 0.032f);
            }
            Redraw(b);
            if (!_done) b.Say("Giữ chuột kéo từ một cổng tới cổng cùng ký hiệu. Xong cả ba thì Enter.");
        }

        static Material PairMat(RepairBay b, int p) => p == 0 ? b.MatLatch : p == 1 ? b.MatDone : b.MatPart;

        void Redraw(RepairBay b)
        {
            foreach (var l in _lines) Object.Destroy(l);
            _lines.Clear();
            var lift = new Vector3(0f, 0f, -0.04f);
            for (int p = 0; p < FlowBoard.PairCount; p++)
                for (int i = 1; i < _paths[p].Count; i++)
                    _lines.Add(Wires.Segment(b, _root, Pos(_paths[p][i - 1]) + lift, Pos(_paths[p][i]) + lift, 0.07f, PairMat(b, p)));
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, 1, string.Join(".", _paths[0]) + ";" + string.Join(".", _paths[1]) + ";" + string.Join(".", _paths[2]));

        int Owner(int cell) { for (int p = 0; p < FlowBoard.PairCount; p++) if (_paths[p].Contains(cell)) return p; return -1; }

        static void Truncate(List<int> path, int at) => path.RemoveRange(at + 1, path.Count - at - 1);

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryReleased) { if (_active >= 0) Save(b); _active = -1; return; }
            if (!inp.PrimaryHeld && !inp.PrimaryPressed) return;
            if (!(b.Pick() is RepairPart part) || part.kind != "cell") return;
            int c = part.index;
            if (inp.PrimaryPressed)
            {
                int pair = FlowBoard.PairAt(c);
                if (pair >= 0) { _active = pair; _paths[pair].Clear(); _paths[pair].Add(c); }   // bắt đầu lại từ cổng
                else { _active = Owner(c); if (_active >= 0) Truncate(_paths[_active], _paths[_active].IndexOf(c)); }
                Redraw(b);
                return;
            }
            if (_active < 0) return;
            var path = _paths[_active];
            int at = path.IndexOf(c);
            if (at >= 0) { if (at == path.Count - 1) return; Truncate(path, at); }
            else
            {
                if (path.Count == 0 || FlowBoard.Connected(_active, path) || !FlowBoard.Adjacent(path[path.Count - 1], c)) return;
                int pair = FlowBoard.PairAt(c);
                if (FlowBoard.Blocked.Contains(c) || (pair >= 0 && pair != _active) || Owner(c) >= 0) return;
                path.Add(c);
            }
            Redraw(b);
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!FlowBoard.Solved(_paths)) { b.Fail("Còn cặp cổng chưa nối thông."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Đường chính và đường phụ thông suốt."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R12: tháo cầu chì hỏng → chọn cầu chì tương thích (tải 4–6, không cháy) kéo vào đế → Enter thử mạch.</summary>
    public sealed class R12Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R12";
        static readonly Vector3 Holder = new Vector3(0f, 0.15f, -0.05f);

        sealed class Fuse { public int load; public bool burnt; public string variant = ""; public GameObject go; public Vector3 home; }
        List<Fuse> _fuses;
        GameObject _old; int _in = -1, _drag = -1; bool _removed, _done; Vector3 _grab;

        public string ManualNote => "Cầu chì tương thích: chịu tải " + FuseRules.MinLoad + "–" + FuseRules.MaxLoad
            + " đơn vị, không cháy. Loại B (nếu có): lõi ổn định hơn khi hiệu chỉnh nhưng trần công suất còn 80.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            if (int.TryParse(b.Machine.PuzzleState(Id), out var saved)) _in = saved;
            _removed = _done || b.Machine.CurrentStep(Id) >= 1;
            bool usedB = b.World.IsSet(new FlagId(CoreFlags.Com01B));

            F.Box(root, "HolderPlate", Holder + new Vector3(0f, 0f, 0.09f), 0.62f, 0.38f, A.Recess);
            for (int i = -1; i <= 1; i += 2) F.Box(root, "Clip", Holder + new Vector3(0f, i * 0.155f, 0.075f), 0.3f, 0.05f, A.Brass);
            b.Label(root, "ĐẾ CẦU CHÌ", Holder + new Vector3(0f, 0.3f, -0.1f), 0.018f);

            var basic = new[] { new Fuse { load = 5 }, new Fuse { load = 8 }, new Fuse { load = 5, burnt = true } };
            int rot = Mathf.Abs(b.Seed % 3);
            _fuses = new List<Fuse> { basic[rot], basic[(rot + 1) % 3], basic[(rot + 2) % 3] };
            if (b.Inv.Available(new ItemId("COM01"), FuseRules.VariantB) > 0 || (_done && usedB))
                _fuses.Add(new Fuse { load = 5, variant = FuseRules.VariantB });

            for (int i = 0; i < _fuses.Count; i++)
            {
                var f = _fuses[i];
                f.home = new Vector3((i - (_fuses.Count - 1) * 0.5f) * 0.68f, -0.4f, -0.05f);
                f.go = Wires.Handle(b, root, "Fuse_" + i, f.home, "fuse", i, 0.17f);
                F.Fuse(f.go.transform, f.burnt);
                b.Label(f.go.transform, "Tải " + f.load + (f.variant == "" ? "" : " · loại " + f.variant) + " · " + (f.burnt ? "cháy" : "tốt"), new Vector3(0f, -0.255f, -0.1f), 0.015f);
            }
            if (_done) _in = _fuses.FindIndex(f => FuseRules.Compatible(f.load, f.burnt) && f.variant == (usedB ? FuseRules.VariantB : ""));
            if (_in >= _fuses.Count) _in = -1;
            if (_in >= 0) _fuses[_in].go.transform.localPosition = Holder;
            if (!_removed)
            {
                _old = Wires.Handle(b, root, "OldFuse", Holder, "old", 0, 0.2f);
                F.Fuse(_old.transform, true);
                b.Label(_old.transform, "hỏng", new Vector3(0f, -0.255f, -0.1f), 0.015f);
            }
            if (!_done) b.Say(_removed ? "Chọn cầu chì tương thích, kéo vào đế, Enter thử mạch." : "Bấm vào cầu chì hỏng để tháo.");
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _removed ? 1 : 0, _in.ToString(CultureInfo.InvariantCulture));

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart p)
            {
                if (p.kind == "old") { _removed = true; _old.SetActive(false); Save(b); b.Say("Đã tháo cầu chì hỏng. Chọn cầu chì tương thích."); return; }
                if (p.kind == "fuse" && b.PointerOnPlane(out var g))
                {
                    if (!_removed) { b.Fail("Tháo cầu chì hỏng trước."); return; }
                    _drag = p.index; _grab = _fuses[_drag].go.transform.position - g;
                    if (_in == _drag) _in = -1;
                }
            }
            if (_drag < 0) return;
            var t = _fuses[_drag].go.transform;
            if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
            if (!inp.PrimaryReleased) return;
            if (Vector2.Distance(t.localPosition, Holder) < 0.25f)
            {
                if (_in >= 0) _fuses[_in].go.transform.localPosition = _fuses[_in].home;
                _in = _drag; t.localPosition = Holder;
            }
            else t.localPosition = _fuses[_drag].home;
            _drag = -1; Save(b);
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_removed || _in < 0) { b.Fail("Chưa có cầu chì trong đế."); return; }
            var f = _fuses[_in];
            if (!FuseRules.Compatible(f.load, f.burnt)) { b.Fail(f.burnt ? "Mạch không thông — cầu chì đã cháy (không mất gì)." : "Không tương thích — sai mức tải (không mất gì)."); return; }
            var flag = new FlagId(CoreFlags.Com01B);
            if (f.variant == FuseRules.VariantB) b.World.Set(flag); else b.World.Clear(flag);
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss, f.variant)) { _done = true; b.Say("Cầu chì báo xanh."); b.OnTaskCompleted(Id); }
            else { b.World.Clear(flag); b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss)); }
        }
    }
}
