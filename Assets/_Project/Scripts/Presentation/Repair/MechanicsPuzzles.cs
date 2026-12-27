using System.Globalization;
using SevenDays.Core;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;
using L = SevenDays.Presentation.Repair.PanelLayout;

namespace SevenDays.Presentation.Repair
{
    /// <summary>Puzzle có thêm "dữ liệu gốc" hiện trong manual (phím M).</summary>
    public interface IHasManualNote { string ManualNote { get; } }

    // M01 · Cụm bánh răng (hình M01): vòng quay và bánh răng bên trái, tấm kết cấu trên phải, cần chiều quay và nút THỬ dưới phải.

    /// <summary>R01: kéo tấm kết cấu vào khung (sai lệch ≤5 cm, tấm kỹ ≤10 cm), siết 4 ốc ở bốn góc, THỬ/Enter xác nhận. Cần BOOK01 + CRA01 ×1.</summary>
    public sealed class R01Puzzle : IBayPuzzle, IGuided
    {
        const string Id = "R01";
        static Vector3 Mold => L.P(L.Plate, -0.01f);
        static Vector3 Home => L.P(new Vector2(L.Plate.x, 480f), -0.03f);   // tấm mới nằm chờ dưới khung

        readonly GameObject[] _screws = new GameObject[4];
        GameObject _plate; Vector3 _grab; bool _drag, _placed, _done; int _mask;

        public string Guide(RepairBay b)
            => !_placed ? "Kéo tấm kết cấu vào khung phía trên." : _mask != PlateRules.AllScrews ? "Bấm vào 4 ốc ở bốn góc để siết chặt." : "Nhấn THỬ để kiểm tra.";

        public void Build(RepairBay b, Transform root)
        {
            _plate = Wires.Handle(b, root, "Plate", Home, "plate", 0, A.U(110f));
            ModuleBoard.PlateWithBolts(_plate.transform, Vector3.zero, false);
            for (int i = 0; i < 4; i++)
            {
                var d = L.Bolt(i) - L.Plate;
                A.Circle(_plate.transform, "Hole_" + i, new Vector3(A.U(d.x), -A.U(d.y), -0.006f), 9f, A.Recess, 2f, 16);
            }

            bool completed = b.Machine.IsCompleted(Id);
            int.TryParse(b.Machine.PuzzleState(Id), out _mask);
            _placed = completed || b.Machine.CurrentStep(Id) > 0;
            if (completed) _mask = PlateRules.AllScrews;
            if (_placed) Seat(b, root);
            _done = completed;
        }

        void Seat(RepairBay b, Transform root)
        {
            _plate.transform.localPosition = Mold;
            _plate.GetComponent<Collider>().enabled = false;
            for (int i = 0; i < 4; i++)
            {
                _screws[i] = Wires.Handle(b, root, "Screw_" + i, L.P(L.Bolt(i), -0.02f), "screw", i, A.U(20f));
                A.Hex6(_screws[i].transform, "Head", Vector3.zero, 14f, A.Accent);
                if ((_mask & (1 << i)) != 0) A.Tint(_screws[i].transform.Find("Head").gameObject, A.Wood);
            }
        }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart p)
            {
                if (p.kind == "plate" && !_placed && b.PointerOnPlane(out var w0)) { _drag = true; _grab = _plate.transform.position - w0; }
                else if (p.kind == "screw" && (_mask & (1 << p.index)) == 0)
                {
                    _mask |= 1 << p.index;
                    A.Tint(_screws[p.index].transform.Find("Head").gameObject, A.Wood);
                    _screws[p.index].transform.localRotation = Quaternion.Euler(0f, 0f, 30f);
                    b.Step(); Save(b);
                }
            }
            if (_drag && inp.PrimaryHeld && b.PointerOnPlane(out var w)) _plate.transform.position = new Vector3(w.x + _grab.x, w.y + _grab.y, _plate.transform.position.z);
            if (_drag && inp.PrimaryReleased)
            {
                _drag = false;
                var d = _plate.transform.localPosition - Mold;
                float tol = Tolerance(b);
                if (PlateRules.Within(d.x, d.y, tol)) { _placed = true; Seat(b, _plate.transform.parent); Save(b); b.Step(); b.Say("Tấm khớp khung!"); }
                else b.Fail("Sai lệch " + PlateRules.ErrorCm(d.x, d.y).ToString("0") + " cm (cần ≤" + tol.ToString("0") + " cm) — kéo chỉnh tiếp.");
            }
        }

        static float Tolerance(RepairBay b)
            => b.Inv.Available(new SevenDays.Data.ItemId("CRA01"), CraftQuality.Fine) > 0 ? PlateRules.FineToleranceCm : PlateRules.StandardToleranceCm;

        void Save(RepairBay b) => b.Machine.SetProgress(Id, 1, _mask.ToString(CultureInfo.InvariantCulture));

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_placed) { b.Fail("Đặt tấm vào khung trước."); return; }
            if (_mask != PlateRules.AllScrews) { b.Fail("Còn ốc chưa siết — tấm chưa được cố định."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Tấm đã cố định!"); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R02: kéo hai nửa tấm nứt về khung, giữ chuột rà dọc đường nứt để hàn, phủ từ 90 % rồi THỬ/Enter. Cần BOOK01 + CON01 ×1.</summary>
    public sealed class R02Puzzle : IBayPuzzle, IGuided
    {
        const string Id = "R02";
        const int Segments = 20;
        static readonly Vector2[] TargetPx = { new Vector2(L.Plate.x - L.PlateW * 0.25f, L.Plate.y), new Vector2(L.Plate.x + L.PlateW * 0.25f, L.Plate.y) };
        static readonly Vector2[] HomePx = { new Vector2(L.Plate.x - 82f, 480f), new Vector2(L.Plate.x + 82f, 480f) };

        readonly GameObject[] _pieces = new GameObject[2];
        readonly GameObject[] _seg = new GameObject[Segments];
        readonly Vector3[] _segAt = new Vector3[Segments];
        readonly bool[] _in = new bool[2];
        WeldTrack _track; int _drag = -1; Vector3 _grab; bool _welding, _done, _dirty;

        static Vector3 Target(int i) => L.P(TargetPx[i], -0.005f);
        static Vector3 Home(int i) => L.P(HomePx[i], -0.03f);

        public string Guide(RepairBay b)
            => !(_in[0] && _in[1]) ? "Kéo hai nửa tấm vào khung phía trên cho khớp nhau."
             : !_track.Passed ? "Giữ chuột, rà dọc đường nứt màu cam để hàn (đã được " + _track.CoveragePercent + " %)." : "Mối hàn đã đủ kín. Nhấn THỬ để kiểm tra.";

        public void Build(RepairBay b, Transform root)
        {
            float w = L.PlateW * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                _pieces[i] = Wires.Handle(b, root, "Piece_" + i, Home(i), "piece", i, A.U(80f));
                A.Rect(_pieces[i].transform, "Half", Vector3.zero, w, L.PlateH, ModuleBoard.BasePlate, 4f);
                float edge = i == 0 ? w * 0.5f - 6f : -w * 0.5f + 6f;   // mép nứt răng cưa
                for (int k = 0; k < 6; k++)
                    A.Segment(_pieces[i].transform, "Jag", new Vector3(A.U(edge + (k % 2 == 0 ? -4f : 4f)), A.U(96f - k * 32f), -0.004f), new Vector3(A.U(edge + (k % 2 == 0 ? 4f : -4f)), A.U(96f - (k + 1) * 32f), -0.004f), 3f, A.Ink);
                float rivet = i == 0 ? -w * 0.3f : w * 0.3f;
                A.Hex6(_pieces[i].transform, "Rivet_a", new Vector3(A.U(rivet), A.U(78f), -0.004f), 12f, A.Wood);
                A.Hex6(_pieces[i].transform, "Rivet_b", new Vector3(A.U(rivet), A.U(-78f), -0.004f), 12f, A.Wood);
            }
            bool completed = b.Machine.IsCompleted(Id);
            int step = b.Machine.CurrentStep(Id);
            int.TryParse(b.Machine.PuzzleState(Id), out int mask);
            _track = new WeldTrack(Segments, completed ? int.MaxValue : mask);
            for (int i = 0; i < 2; i++) if (completed || (step & (1 << i)) != 0) Seat(i);
            if (_in[0] && _in[1]) ShowCrack(root);
            _done = completed;
        }

        void Seat(int i)
        {
            _in[i] = true; _pieces[i].transform.localPosition = Target(i);
            _pieces[i].GetComponent<Collider>().enabled = false;
        }

        void ShowCrack(Transform root)
        {
            // Ghép khít rồi thì bỏ hai mép răng cưa, chỉ còn đường nứt để rà.
            foreach (var piece in _pieces)
                foreach (Transform part in piece.transform) if (part.name == "Jag") part.gameObject.SetActive(false);
            var pts = ModuleBoard.CrackPoints();
            for (int i = 0; i < Segments; i++)
            {
                float t0 = i / (float)Segments * (pts.Length - 1), t1 = (i + 1) / (float)Segments * (pts.Length - 1);
                Vector2 Pt(float t) { int k = Mathf.Min((int)t, pts.Length - 2); return Vector2.Lerp(pts[k], pts[k + 1], t - k); }
                var a = A.At(Pt(t0).x, Pt(t0).y, -0.012f); var c = A.At(Pt(t1).x, Pt(t1).y, -0.012f);
                _segAt[i] = (a + c) * 0.5f;
                _seg[i] = new GameObject("Crack_" + i);
                _seg[i].transform.SetParent(root, false);
                var bar = A.Segment(_seg[i].transform, "Fill", a, c, 8f, _track.IsWelded(i) ? A.Ok : A.Accent);
                bar.name = "Fill";
            }
        }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            bool joined = _in[0] && _in[1];
            if (inp.PrimaryPressed)
            {
                if (joined) _welding = true;
                else if (b.Pick() is RepairPart p && p.kind == "piece" && b.PointerOnPlane(out var w0)) { _drag = p.index; _grab = _pieces[_drag].transform.position - w0; }
            }
            if (_drag >= 0 && inp.PrimaryHeld && b.PointerOnPlane(out var w)) _pieces[_drag].transform.position = new Vector3(w.x + _grab.x, w.y + _grab.y, _pieces[_drag].transform.position.z);
            if (_drag >= 0 && inp.PrimaryReleased)
            {
                int i = _drag; _drag = -1;
                var d = _pieces[i].transform.localPosition - Target(i);
                if (new Vector2(d.x, d.y).magnitude < 0.25f)
                {
                    Seat(i); Save(b); b.Step();
                    if (_in[0] && _in[1]) { ShowCrack(_pieces[i].transform.parent); b.Say("Hai nửa đã khớp!"); }
                }
                else _pieces[i].transform.localPosition = Home(i);
            }
            if (_welding && inp.PrimaryHeld && b.PointerLocal(out var lp))
                for (int i = 0; i < Segments; i++)
                    if (_seg[i] != null && Vector2.Distance(lp, _segAt[i]) < A.U(16f) && _track.Weld(i)) { A.Tint(_seg[i].transform.Find("Fill").gameObject, A.Ok); b.Step(); _dirty = true; }
            if (_welding && inp.PrimaryReleased)
            {
                _welding = false;
                if (_dirty) { _dirty = false; Save(b); b.Say("Độ phủ mối hàn: " + _track.CoveragePercent + " %" + (_track.Passed ? ", đạt." : " (cần từ " + WeldTrack.PassPercent + " %).")); }
            }
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, (_in[0] ? 1 : 0) | (_in[1] ? 2 : 0), _track.Mask.ToString(CultureInfo.InvariantCulture));

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!(_in[0] && _in[1])) { b.Fail("Ghép đủ hai nửa tấm trước."); return; }
            if (!_track.Passed) { b.Fail("Độ phủ " + _track.CoveragePercent + " % (cần từ " + WeldTrack.PassPercent + " %) — hàn thêm chỗ còn sáng."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Mối hàn kín!"); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R03 (LV1, ME03): kéo bánh răng nhỏ vào trục cạnh bánh răng lớn, xoay cho vạch cam trùng vạch xanh (sai góc ≤5°, bánh răng kỹ ≤10°), THỬ/Enter. Cần BOOK01 + CRA02 ×1.</summary>
    public sealed class R03Puzzle : IBayPuzzle, IGuided
    {
        const string Id = "R03";
        GameObject _gear, _ghost; Transform _gearRot;
        bool _drag, _placed, _rotating, _done;
        float _angle, _target, _offset;

        static Vector3 Axle => L.P(L.SmallGear, -0.005f);
        static Vector3 Home => L.P(L.SmallGearHome, -0.03f);

        public string Guide(RepairBay b)
            => _placed ? "Giữ chuột xoay bánh răng cho vạch cam trùng vạch xanh, rồi nhấn THỬ." : "Kéo bánh răng nhỏ vào trục trống cạnh bánh răng lớn.";

        public void Build(RepairBay b, Transform root)
        {
            _target = GearRules.TargetFromSeed(b.Seed);
            // trục trống và vạch đích màu xanh ngay ngoài vành răng
            _ghost = A.Ring(root, "AxleGhost", L.P(L.SmallGear, 0.02f), L.SmallTip - 3f, L.SmallTip, A.InkSoft, 0f);
            A.Circle(root, "Axle", L.P(L.SmallGear, 0.02f), 10f, A.InkSoft);
            var mark = new GameObject("TargetMark").transform;
            mark.SetParent(root, false); mark.localPosition = L.P(L.SmallGear, 0.01f);
            mark.localRotation = Quaternion.Euler(0f, 0f, _target);
            A.Rect(mark, "Bar", new Vector3(0f, A.U(L.SmallTip + 16f), 0f), 10f, 24f, A.Ok, 3f, 2f);

            var pivot = new GameObject("Gear");
            pivot.transform.SetParent(root, false);
            pivot.transform.localPosition = Home;
            _gear = pivot; _gearRot = pivot.transform;
            Wires.Handle(b, pivot.transform, "GearDisc", Vector3.zero, "gear", 0, A.U(L.SmallTip));
            A.Gear(pivot.transform, "Shape", Vector3.zero, L.SmallRoot, L.SmallTip, L.SmallTeeth, A.Wood, 10f);
            A.Rect(pivot.transform, "GearMark", new Vector3(0f, A.U(30f), -0.008f), 9f, 22f, A.Accent, 3f, 2f);

            if (b.Machine.IsCompleted(Id)) { _done = true; _placed = true; _angle = _target; Apply(); _gear.transform.localPosition = Axle; }
            else if (b.Machine.CurrentStep(Id) > 0)
            {
                _placed = true; _gear.transform.localPosition = Axle;
                float.TryParse(b.Machine.PuzzleState(Id), NumberStyles.Float, CultureInfo.InvariantCulture, out _angle);
                Apply();
            }
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, 1, _angle.ToString("R", CultureInfo.InvariantCulture));

        void Apply() { _ghost.SetActive(!_placed); _gearRot.localRotation = Quaternion.Euler(0f, 0f, _angle); }

        static float AngleOf(Vector3 w, Vector3 center) => Vector2.SignedAngle(Vector2.up, new Vector2(w.x - center.x, w.y - center.y));

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart p && p.kind == "gear")
            {
                if (!_placed) _drag = true;
                else if (b.PointerOnPlane(out var w0)) { _rotating = true; _offset = _angle - AngleOf(w0, _gear.transform.position); }
            }
            if (_drag && inp.PrimaryHeld && b.PointerOnPlane(out var w)) _gear.transform.position = new Vector3(w.x, w.y, _gear.transform.position.z);
            if (_drag && inp.PrimaryReleased)
            {
                _drag = false;
                var d = _gear.transform.localPosition - Axle;
                if (new Vector2(d.x, d.y).magnitude < A.U(70f))
                {
                    _gear.transform.localPosition = Axle; _placed = true; Apply();
                    Save(b); b.Step();
                }
                else _gear.transform.localPosition = Home;
            }
            if (_rotating && inp.PrimaryHeld && b.PointerOnPlane(out var w2)) { _angle = AngleOf(w2, _gear.transform.position) + _offset; Apply(); }
            if (_rotating && inp.PrimaryReleased) { _rotating = false; Save(b); }
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_placed) { b.Fail("Lắp bánh răng vào trục trước."); return; }
            // Bánh răng gia công kỹ được lệch 10° thay vì 5°.
            float tolerance = b.Inv.Available(new SevenDays.Data.ItemId("CRA02"), CraftQuality.Fine) > 0 ? GearRules.FineTolerance : GearRules.StandardTolerance;
            if (!GearRules.Within(_angle, _target, tolerance)) { b.Fail("Chưa ăn khớp — xoay lại cho vạch cam trùng vạch xanh (thử lại không mất gì)."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Bánh răng ăn khớp!"); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>
    /// R04 (GDD v3.4 §5.4): giữ chuột rót dầu đúng 3/5 chỗ trên hình máy (hai trục bánh răng, ổ trục vòng quay; bỏ qua tấm vỏ và bu lông), thả khi vòng
    /// đo vào vạch xanh 80–100 %, quá vạch thì tràn và phải giữ 1 giây để lau. Gạt cần chiều quay rồi THỬ: đúng chiều chạy đủ 5 giây, sai chiều tự dừng sau 2 giây.
    /// Cần R01–R03, R20 + CON02 ×1. Vị trí theo hình M01 nên không đảo theo seed nữa.
    /// </summary>
    public sealed class R04Puzzle : IBayPuzzle, IGuided, IHasManualNote
    {
        const string Id = "R04";
        const int GaugeSteps = 10;   // vòng đo quanh mỗi điểm: 8 nấc đầu màu dầu, 2 nấc cuối là vạch xanh
        // điểm tra dầu theo thứ tự LubeRules.PartNames
        static readonly Vector2[] Spots = { L.BigGear, L.SmallGear, L.Bearing(2), new Vector2(L.Plate.x - 20f, L.Plate.y - 10f), L.Bolt(3) };
        static readonly float[] SpotRadius = { 26f, 20f, 24f, 46f, 18f };

        readonly GameObject[] _drops = new GameObject[LubeRules.PointCount];
        readonly Story.BenchWatch _benchWatch = new Story.BenchWatch();
        Transform _big, _small, _lever; TextMesh _dirText; int _mask, _seed; bool _cw = true, _done; float _run = -1f;
        readonly GameObject[,] _gauge = new GameObject[LubeRules.PointCount, GaugeSteps];
        readonly GameObject[] _gaugeBack = new GameObject[LubeRules.PointCount];
        readonly float[] _level = new float[LubeRules.PointCount]; readonly bool[] _spilled = new bool[LubeRules.PointCount];
        int _hold = -1; bool _wiping; float _wiped;

        public string ManualNote => "SỔ TAY (nguồn chẩn đoán phụ)\nChỉ tra dầu vào chỗ có chuyển động quay: trục và ổ trục.\nKhông tra vỏ bảo vệ hay bu lông cố định.\nChiều quay đúng: "
            + (LubeRules.Clockwise(_seed) ? "thuận" : "ngược") + " chiều kim đồng hồ.\nGiữ chuột để rót, thả khi vòng đo tới vạch xanh (80–100 %). Tràn hoặc rót nhầm chỗ: giữ chuột 1 giây để lau.";

        public string Guide(RepairBay b)
        {
            if (_run >= 0f) return "Đang chạy thử…";
            int oiled = 0;
            for (int i = 0; i < LubeRules.PointCount; i++) { if (_spilled[i]) return "Dầu bị tràn. Giữ chuột lên chỗ đó 1 giây để lau."; if ((_mask & (1 << i)) != 0) oiled++; }
            return oiled < LubeRules.CorrectCount ? "Giữ chuột rót dầu vào chỗ có chuyển động quay, thả khi tới vạch xanh. Xem sổ tay [M]." : "Gạt cần chọn chiều quay, rồi nhấn THỬ.";
        }

        public void Build(RepairBay b, Transform root)
        {
            _seed = b.Seed;
            _big = A.Gear(root, "BigGear", L.P(L.BigGear, 0.02f), L.BigRoot, L.BigTip, L.BigTeeth, A.Clay, 22f).transform;
            _small = A.Gear(root, "SmallGear", L.P(L.SmallGear, 0.02f), L.SmallRoot, L.SmallTip, L.SmallTeeth, A.Wood, 10f).transform;

            for (int i = 0; i < LubeRules.PointCount; i++)
            {
                var point = Wires.Handle(b, root, "Oil_" + i, L.P(Spots[i], -0.015f), "oil", i, A.U(SpotRadius[i]));
                A.Ring(point.transform, "Target", Vector3.zero, 9f, 12f, A.InkSoft, 0f);
                _drops[i] = A.Circle(point.transform, "OilDrop", new Vector3(A.U(16f), A.U(14f), -0.004f), 9f, A.Oil, 2f, 20);
                _gaugeBack[i] = A.Ring(point.transform, "Gauge", new Vector3(0f, 0f, -0.012f), 32f, 44f, A.Recess, 2f);
                A.Arc(_gaugeBack[i].transform, "Zone", new Vector3(0f, 0f, -0.002f), 47f, 53f, 90f - 8 * 36f, 90f - GaugeSteps * 36f, A.Ok);   // vạch đích 80–100 %
                for (int k = 0; k < GaugeSteps; k++)   // đầy dần theo chiều kim, bắt đầu từ đỉnh
                    _gauge[i, k] = A.Arc(point.transform, "Gauge_" + k, new Vector3(0f, 0f, -0.016f), 33f, 43f, 90f - k * 36f - 2f, 90f - (k + 1) * 36f + 2f, k < 8 ? A.Oil : A.Ok);
            }
            var dir = Wires.Handle(b, root, "Direction", L.P(L.LeverBox, -0.01f), "dir", 0, A.U(55f));
            _lever = ModuleBoard.DirectionLever(root, true);
            _dirText = A.Text(dir.transform, "", new Vector3(0f, A.U(-64f), -0.01f), 15f, A.Ink);

            bool completed = b.Machine.IsCompleted(Id);
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == 2) { int.TryParse(parts[0], out _mask); _cw = parts[1] != "0"; }
            if (completed) { _mask = LubeRules.CorrectMask; _cw = LubeRules.Clockwise(_seed); _done = true; }
            for (int i = 0; i < LubeRules.PointCount; i++) _level[i] = (_mask & (1 << i)) != 0 ? 0.9f : 0f;
            Refresh();
            _benchWatch.Build(b, root);
        }

        void Refresh()
        {
            for (int i = 0; i < LubeRules.PointCount; i++)
            {
                bool measuring = !_done && _level[i] > 0f && (_hold == i || (_mask & (1 << i)) == 0);
                _drops[i].SetActive(_level[i] > 0f && !(measuring && !_spilled[i]));
                _drops[i].transform.localScale = Vector3.one * (_spilled[i] ? 2.4f : 1f);
                _gaugeBack[i].SetActive(measuring);
                for (int k = 0; k < GaugeSteps; k++) _gauge[i, k].SetActive(measuring && _level[i] * GaugeSteps > k + 0.001f);
            }
            _lever.localRotation = Quaternion.Euler(0f, 0f, _cw ? -38f : 38f);
            _dirText.text = _cw ? "QUAY THUẬN" : "QUAY NGƯỢC";
        }

        public void Tick(RepairBay b)
        {
            if (_run >= 0f)
            {
                _run += Time.deltaTime;
                float speed = (_cw ? -220f : 220f) * Time.deltaTime;
                _big.Rotate(0f, 0f, speed, Space.Self);
                _small.Rotate(0f, 0f, -speed * L.BigTeeth / L.SmallTeeth, Space.Self);
                if (_run < (_cw == LubeRules.Clockwise(_seed) ? LubeRules.RunSeconds : LubeRules.WrongRunSeconds)) return;
                _run = -1f;
                if (_cw != LubeRules.Clockwise(_seed)) { b.Fail("NGƯỢC CHIỀU — bánh răng trượt, máy tự dừng. Gạt lại cần chiều quay."); return; }
                if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Vòng quay trơn tru!"); b.OnTaskCompleted(Id); }
                else b.Fail("Chạy thử đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
                return;
            }
            if (_hold >= 0) { TickOil(b); return; }
            if (_benchWatch.Tick(b)) return;
            if (_done || b.Input == null || !b.Input.PrimaryPressed || !(b.Pick() is RepairPart p)) return;
            if (p.kind == "oil")
            {
                _hold = p.index; _wiped = 0f;
                _wiping = _spilled[_hold] || (_mask & (1 << _hold)) != 0;
                if (_wiping) b.Say("Giữ chuột để lau dầu…");
            }
            else if (p.kind == "dir") { _cw = !_cw; b.Step(); Save(b); Refresh(); }
        }

        void TickOil(RepairBay b)
        {
            int i = _hold;
            if (b.Input == null || !b.Input.PrimaryHeld)
            {
                _hold = -1;
                if (!_wiping && LubeRules.Filled(_level[i]))
                {
                    _mask |= 1 << i; b.Step(); Save(b); Refresh();
                    b.Say("Dầu vào đúng vạch.");
                    int oiled = 0;
                    for (int k = 0; k < LubeRules.PointCount; k++) if ((_mask & (1 << k)) != 0) oiled++;
                    _benchWatch.TrySpill(b, oiled);
                    return;
                }
                if (!_wiping) b.Say("Mới được " + Mathf.FloorToInt(_level[i] * 100f) + " %. Giữ chuột rót thêm tới vạch xanh.");
                Refresh();
                return;
            }
            if (_wiping)
            {
                _wiped += Time.deltaTime;
                if (_wiped < LubeRules.WipeSeconds) return;
                _level[i] = 0f; _spilled[i] = false; _mask &= ~(1 << i); _hold = -1;
                b.Step(); Save(b); Refresh(); b.Say("Đã lau sạch.");
                return;
            }
            _level[i] += Time.deltaTime / LubeRules.FillSeconds;
            if (LubeRules.Spills(_level[i]))
            {
                _level[i] = 1f; _spilled[i] = true; _hold = -1;
                b.Fail("Rót quá vạch, dầu tràn ra. Giữ chuột 1 giây để lau rồi rót lại.");
            }
            Refresh();
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, 1, _mask.ToString(CultureInfo.InvariantCulture) + "," + (_cw ? "1" : "0"));

        public void Confirm(RepairBay b)
        {
            if (_done || _run >= 0f || _hold >= 0) return;
            for (int i = 0; i < LubeRules.PointCount; i++) if (_spilled[i]) { b.Fail("Còn dầu tràn chưa lau."); return; }
            var r = LubeRules.Evaluate(_mask, _cw, _seed);
            if (r == LubeRules.Result.Jammed) { b.Fail("Vòng quay bị kẹt — đối chiếu sổ tay rồi tra lại (không mất vật phẩm)."); return; }
            _benchWatch.TrySpill(b, LubeRules.CorrectCount);   // save cũ đã tra đủ dầu từ trước
            _run = 0f;
        }
    }
}
