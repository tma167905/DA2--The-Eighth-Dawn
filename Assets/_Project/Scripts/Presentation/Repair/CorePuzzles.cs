using System.Collections.Generic;
using System.Globalization;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;
using L = SevenDays.Presentation.Repair.PanelLayout;

namespace SevenDays.Presentation.Repair
{
    // M02 · Lõi năng lượng (hình M02): vỏ lõi tròn bên trái với ba chốt I–III, tinh thể ở giữa, máy đo bên dưới;
    // bên phải là khe đồng hồ, hai đồng hồ đo Nhiệt H / Ổn định S và hai núm P / K.

    /// <summary>R05 (LV1): bấm 3 chốt đúng thứ tự I → II → III (sai thì đóng lại, thử lại miễn phí), rồi kéo lõi cũ ra khay bên phải.</summary>
    public sealed class R05Puzzle : IBayPuzzle, IGuided
    {
        readonly LatchSequence _seq = new LatchSequence(3);
        readonly GameObject[] _latches = new GameObject[3];
        GameObject _core, _bin;
        bool _drag, _done; Vector3 _grab;

        static Vector3 CoreHome => L.P(L.Crystal, -0.01f);

        public string Guide(RepairBay b) => _seq.AllOpen ? "Kéo lõi cũ ra khay ở phía dưới." : "Bấm mở chốt " + Roman(_seq.Next) + ". Thứ tự: I, II, rồi III.";

        public void Build(RepairBay b, Transform root)
        {
            for (int i = 0; i < 3; i++)
            {
                _latches[i] = Wires.Handle(b, root, "Latch_" + (i + 1), ModuleBoard.LatchPos(i, false) + new Vector3(0f, 0f, -0.01f), "latch", i, A.U(30f));
                ModuleBoard.LatchFace(_latches[i].transform, i, false);
            }
            _core = Wires.Handle(b, root, "OldCore", CoreHome, "core", 0, A.U(80f));
            A.Crystal(_core.transform, "Shape", Vector3.zero, 1f, A.Off, true);

            _bin = new GameObject("CoreBin");
            _bin.transform.SetParent(root, false); _bin.transform.localPosition = L.P(L.CoreTray, 0.02f);
            A.Rect(_bin.transform, "Tray", Vector3.zero, 110f, 84f, A.Recess, 10f, 0f);
            A.Dashed(_bin.transform, "Edge", new Vector3(0f, 0f, -0.004f), 110f, 84f, A.InkSoft);
            A.Text(_bin.transform, "KHAY", new Vector3(0f, A.U(56f), -0.004f), 14f, A.InkSoft);

            if (b.Machine.IsCompleted("R05")) { _done = true; for (int i = 0; i < 3; i++) Open(i); _core.SetActive(false); }
            else if (b.Machine.CurrentStep("R05") > 0)
            {
                _seq.Restore(b.Machine.CurrentStep("R05"));
                for (int i = 0; i < _seq.Next; i++) Open(i);
            }
        }

        static string Roman(int i) => i == 0 ? "I" : i == 1 ? "II" : "III";

        void Open(int i)
        {
            _latches[i].transform.localPosition = ModuleBoard.LatchPos(i, true) + new Vector3(0f, 0f, -0.01f);
            A.Tint(_latches[i].transform.Find("Face").gameObject, A.Off);
        }

        void Reset()
        {
            for (int i = 0; i < 3; i++)
            {
                _latches[i].transform.localPosition = ModuleBoard.LatchPos(i, false) + new Vector3(0f, 0f, -0.01f);
                A.Tint(_latches[i].transform.Find("Face").gameObject, A.Clay);
            }
        }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed)
            {
                var part = b.Pick();
                if (part != null && part.kind == "latch" && !_seq.AllOpen)
                {
                    var r = _seq.Press(part.index);
                    b.Machine.SetProgress("R05", r == LatchSequence.Result.Wrong ? 0 : _seq.Next);
                    if (r == LatchSequence.Result.Wrong) { Reset(); b.Fail("Cạch! Chốt kẹt, các chốt đóng lại. Bắt đầu lại từ chốt I (không mất gì)."); }
                    else
                    {
                        Open(part.index); b.Step();
                        if (r == LatchSequence.Result.AllOpen) { b.World.Set(new FlagId("R05_LatchesOpen")); b.Say("Đã mở hết chốt!"); }
                    }
                }
                else if (part != null && part.kind == "core" && _seq.AllOpen && b.PointerOnPlane(out var g)) { _drag = true; _grab = _core.transform.position - g; }
                else if (part != null && part.kind == "core") b.Fail("Lõi còn bị khóa bởi các chốt bảo vệ.");
            }
            if (_drag && inp.PrimaryHeld && b.PointerOnPlane(out var w)) _core.transform.position = new Vector3(w.x + _grab.x, w.y + _grab.y, _core.transform.position.z);
            if (_drag && inp.PrimaryReleased)
            {
                _drag = false;
                var d = _core.transform.localPosition - _bin.transform.localPosition;
                if (new Vector2(d.x, d.y).magnitude < A.U(90f)) Finish(b);
                else _core.transform.localPosition = CoreHome;
            }
        }

        void Finish(RepairBay b)
        {
            if (b.Machine.TryComplete("R05", b.Inv, b.Know, out var miss))
            {
                _done = true; _core.SetActive(false);
                b.Say("Đã tháo lõi cũ!");
                b.OnTaskCompleted("R05");
            }
            else { _core.transform.localPosition = CoreHome; b.Fail("Chưa thể hoàn tất: " + string.Join("; ", miss)); }
        }

        public void Confirm(RepairBay b) { }
    }

    /// <summary>
    /// R06 (GDD v3.4 §5.6): bấm chọn một viên đá đã nhặt ở bãi đá, Enter đặt lên máy đo; mẫu ngoài ngưỡng bị từ chối và trở về bãi đá (không mất gì).
    /// Mẫu đạt (B hoặc E) thì giữ chuột rà ba mặt cho sáng viền, Enter nhận CRA05. Cần BOOK03, R04 và MAT04 đúng mẫu đã chọn.
    /// </summary>
    public sealed class R06Puzzle : IBayPuzzle, IGuided, IHasManualNote
    {
        const string Id = "R06";
        const int Faces = 3;
        static readonly ItemId Stone = new ItemId("MAT04");
        static readonly Vector2[] FacePx = { new Vector2(0f, -78f), new Vector2(-50f, 70f), new Vector2(50f, 70f) };   // lệch so với tâm tinh thể (pixel hình, y xuống)

        readonly List<GameObject> _samples = new List<GameObject>();
        readonly List<string> _variants = new List<string>();
        readonly GameObject[] _faces = new GameObject[Faces];
        WeldTrack _track; Transform _root; TextMesh _meter; GameObject _stone; string _picked = ""; bool _grinding, _done, _fine;
        const float StandardSeconds = 30f, FineSeconds = 90f;   // GDD v3.4 §5.6, §5.7

        public string ManualNote => "NGƯỠNG LÕI\nNăng lượng " + CrystalSamples.MinEnergy + "–" + CrystalSamples.MaxEnergy + ", ổn định ≥" + CrystalSamples.MinStability
            + ".\nBấm chọn mẫu đá trong vỏ lõi, nhấn THỬ để đặt lên máy đo. Mẫu đạt thì giữ chuột rà qua ba điểm cam trên đá cho sáng viền.\nNút THỬ: lõi chuẩn (30 giây). Chuột phải: mài kỹ thêm một lượt (90 giây), lõi kỹ giúp hiệu chỉnh dễ hơn.";

        static Color SampleColor(string v) => v == "A" ? A.Lilac : v == "B" ? A.Sky : v == "D" ? A.Mint : v == "E" ? A.Gold : A.Off;

        public string Guide(RepairBay b)
        {
            if (_grinding) return !_track.Full ? "Giữ chuột rà qua ba điểm cam trên đá để mài." : _fine ? "Nhấn THỬ để nhận lõi mài kỹ." : "Nhấn THỬ để nhận lõi, hoặc bấm chuột phải để mài kỹ thêm.";
            if (_variants.Count == 0) return "Chưa có đá năng lượng. Nhặt ở bãi đá phía bắc khu định cư.";
            return _picked == "" ? "Bấm chọn một mẫu đá." : "Nhấn THỬ để đo mẫu " + _picked + ".";
        }

        public void Build(RepairBay b, Transform root)
        {
            _root = root;
            _meter = A.Text(root, "MÁY ĐO: —", L.P(L.Meter, 0.01f), 14f, A.Sky);
            if (b.Machine.IsCompleted(Id)) { _done = true; _track = new WeldTrack(Faces, (1 << Faces) - 1); BuildGrinder(b); return; }
            var saved = b.Machine.PuzzleState(Id).Split(',');   // "mẫu,mặt đã mài"
            int mask = 0;
            if (saved.Length >= 2 && CrystalSamples.TryGet(saved[0], out _)) { _picked = saved[0]; int.TryParse(saved[1], out mask); _fine = saved.Length == 3 && saved[2] == CraftQuality.Fine; }
            _track = new WeldTrack(Faces, mask);
            if (b.Machine.CurrentStep(Id) == 2 && _picked != "") { BuildGrinder(b); return; }
            _picked = "";
            BuildSamples(b);
        }

        void BuildSamples(RepairBay b)
        {
            foreach (var s in _samples) if (s != null) Object.Destroy(s);
            _samples.Clear(); _variants.Clear();
            foreach (var st in b.Inv.Stacks())
                if (st.Item == Stone && CrystalSamples.TryGet(st.Variant, out _) && b.Inv.Available(Stone, st.Variant) > 0) _variants.Add(st.Variant);
            _variants.Sort(System.StringComparer.Ordinal);
            if (_variants.Count == 0) A.Dashed(_root, "EmptySocket", L.P(L.Crystal, 0.02f), 140f, 220f, A.InkSoft);
            for (int i = 0; i < _variants.Count; i++)
            {
                var pos = new Vector2(L.Crystal.x + (i - (_variants.Count - 1) * 0.5f) * 84f, L.Crystal.y + 10f);
                var go = Wires.Handle(b, _root, "Sample_" + _variants[i], L.P(pos, -0.01f), "sample", i, A.U(38f));
                A.Crystal(go.transform, "Shape", Vector3.zero, 0.34f, SampleColor(_variants[i]), false);
                A.Text(go.transform, "Mẫu " + _variants[i], new Vector3(0f, A.U(-56f), -0.01f), 15f, A.Ink);
                _samples.Add(go);
            }
        }

        void SaveGrind(RepairBay b) => b.Machine.SetProgress(Id, 2, _picked + "," + _track.Mask.ToString(CultureInfo.InvariantCulture) + (_fine ? "," + CraftQuality.Fine : ""));

        void BuildGrinder(RepairBay b)
        {
            _grinding = true;
            foreach (var s in _samples) if (s != null) Object.Destroy(s);
            _samples.Clear();
            _stone = A.Crystal(_root, "Stone", L.P(L.Crystal, 0.01f), 1f, _track.Full ? SampleColor(_picked) : A.Off, false);
            for (int i = 0; i < Faces; i++)
            {
                var at = L.Crystal + FacePx[i];
                _faces[i] = A.Circle(_root, "Face_" + i, L.P(at, -0.01f), 14f, _track.IsWelded(i) ? A.Ok : A.Accent);
            }
            if (CrystalSamples.TryGet(_picked, out var s2)) _meter.text = $"{s2.Name} · NL {s2.Energy} · ÔĐ {s2.Stability}";
        }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            if (!_grinding)
            {
                if (!b.Input.PrimaryPressed || !(b.Pick() is RepairPart p) || p.kind != "sample" || p.index >= _variants.Count) return;
                _picked = _variants[p.index];
                for (int i = 0; i < _samples.Count; i++) _samples[i].transform.localScale = Vector3.one * (i == p.index ? 1.3f : 1f);
                return;
            }
            if (b.Input.SecondaryPressed && _track.Full && !_fine)
            {
                // Mài kỹ (GDD v3.4 §5.6): thêm một lượt qua ba mặt.
                _fine = true;
                _track = new WeldTrack(Faces);
                foreach (var f in _faces) if (f != null) A.Tint(f, A.Accent);
                A.Tint(_stone, A.Off);
                SaveGrind(b);
                b.Say("Mài kỹ: rà lại ba mặt thêm một lượt.");
                return;
            }
            if (!b.Input.PrimaryHeld || !b.PointerLocal(out var w)) return;
            for (int i = 0; i < Faces; i++)
                if (!_track.IsWelded(i) && Vector2.Distance(w, _faces[i].transform.localPosition) < A.U(26f) && _track.Weld(i))
                {
                    A.Tint(_faces[i], A.Ok); b.Step();
                    SaveGrind(b);
                    if (_track.Full)
                    {
                        A.Tint(_stone, SampleColor(_picked));
                        b.Say("Ba mặt đã sáng viền!");
                    }
                }
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_grinding)
            {
                if (!CrystalSamples.TryGet(_picked, out var s)) { b.Fail("Chọn một mẫu trước."); return; }
                _meter.text = $"{s.Name} · NL {s.Energy} · ÔĐ {s.Stability}";
                string why = CrystalSamples.Rejection(s);
                if (why.Length > 0)
                {
                    // Mẫu trở về bãi đá: bỏ khỏi túi và cho nhặt lại (GDD v3.4 §5.6).
                    b.Inv.TryConsume(new[] { new ItemStack(Stone, 1, s.Name) });
                    b.World.Clear(new FlagId("Picked_A01_MAT04_" + s.Name));
                    _picked = "";
                    BuildSamples(b);
                    b.Fail("BÀN TỪ CHỐI: " + why + ". Mẫu trở về bãi đá.");
                    return;
                }
                b.Machine.SetProgress(Id, 2, _picked + ",0");
                BuildGrinder(b); b.Say("Mẫu đạt!");
                return;
            }
            if (!_track.Full) { b.Fail("Còn mặt chưa mài (" + _track.CoveragePercent + " %)."); return; }
            var flag = new FlagId(CoreFlags.SampleE);
            if (_picked == "E") b.World.Set(flag); else b.World.Clear(flag);
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss, _picked, _fine ? CraftQuality.Fine : ""))
            {
                _done = true;
                b.SpendGameTime(_fine ? FineSeconds : StandardSeconds);
                b.Say(_fine ? "Nhận tinh thể lõi, bản mài kỹ." : "Nhận tinh thể lõi.");
                b.OnTaskCompleted(Id);
            }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R07 (GDD v3.4 §5.6): làm ngược R05 — kéo tinh thể lõi từ khay vào vỏ, khóa chốt III, rồi II, rồi I, Enter. Sai thứ tự thì chốt bật ra. Cần R05, R06 + CRA05.</summary>
    public sealed class R07Puzzle : IBayPuzzle, IGuided
    {
        const string Id = "R07";
        static Vector3 Socket => L.P(L.Crystal, -0.01f);
        static Vector3 Home => L.P(L.CoreTray, -0.03f);
        const float HomeScale = 0.5f;

        readonly GameObject[] _latches = new GameObject[3];
        GameObject _crystal, _socket; int _locked; bool _placed, _drag, _done; Vector3 _grab;

        public string Guide(RepairBay b)
            => !_placed ? "Kéo tinh thể từ khay vào vỏ lõi." : _locked < CoreLockOrder.Count ? "Khóa ba chốt theo thứ tự ngược với lúc tháo." : "Nhấn THỬ để kiểm tra.";

        public void Build(RepairBay b, Transform root)
        {
            _socket = A.Dashed(root, "EmptySocket", L.P(L.Crystal, 0.02f), 140f, 220f, A.InkSoft);
            var tray = new GameObject("CoreTray"); tray.transform.SetParent(root, false); tray.transform.localPosition = L.P(L.CoreTray, 0.02f);
            A.Rect(tray.transform, "Tray", Vector3.zero, 110f, 84f, A.Recess, 10f, 0f);
            A.Text(tray.transform, "KHAY", new Vector3(0f, A.U(56f), -0.004f), 14f, A.InkSoft);

            _crystal = Wires.Handle(b, root, "CoreCrystal", Home, "crystal", 0, A.U(80f));
            A.Crystal(_crystal.transform, "Shape", Vector3.zero, 1f, A.Sky, false);
            _crystal.transform.localScale = Vector3.one * HomeScale;
            for (int i = 0; i < 3; i++)
            {
                _latches[i] = Wires.Handle(b, root, "Lock_" + (i + 1), ModuleBoard.LatchPos(i, true) + new Vector3(0f, 0f, -0.01f), "lock", i, A.U(30f));
                ModuleBoard.LatchFace(_latches[i].transform, i, true);
            }

            _done = b.Machine.IsCompleted(Id);
            _placed = _done || b.Machine.CurrentStep(Id) >= 1;
            int.TryParse(b.Machine.PuzzleState(Id), out _locked);
            if (_locked < 0 || _locked > CoreLockOrder.Count) _locked = 0;   // save cũ lưu dạng bitmask: khóa lại từ đầu
            if (_done) _locked = CoreLockOrder.Count;
            if (_placed) Seat();
            for (int k = 0; k < _locked; k++) Lock(CoreLockOrder.Order[k]);
        }

        void Seat() { _socket.SetActive(false); _crystal.transform.localPosition = Socket; _crystal.transform.localScale = Vector3.one; }

        void Lock(int i)
        {
            _latches[i].transform.localPosition = ModuleBoard.LatchPos(i, false) + new Vector3(0f, 0f, -0.01f);
            A.Tint(_latches[i].transform.Find("Face").gameObject, A.Clay);
        }

        void Unlock(int i)
        {
            _latches[i].transform.localPosition = ModuleBoard.LatchPos(i, true) + new Vector3(0f, 0f, -0.01f);
            A.Tint(_latches[i].transform.Find("Face").gameObject, A.Off);
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _placed ? 1 : 0, _locked.ToString(CultureInfo.InvariantCulture));

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart p)
            {
                if (p.kind == "crystal" && !_placed && b.PointerOnPlane(out var g)) { _drag = true; _grab = _crystal.transform.position - g; _crystal.transform.localScale = Vector3.one * 0.8f; }
                else if (p.kind == "lock")
                {
                    if (!_placed) { b.Fail("Lắp tinh thể vào vỏ trước khi khóa."); return; }
                    if (_locked >= CoreLockOrder.Count || System.Array.IndexOf(CoreLockOrder.Order, p.index) < _locked) return;   // đã khóa
                    if (p.index == CoreLockOrder.Next(_locked)) { Lock(p.index); _locked++; b.Step(); }
                    else
                    {
                        // Sai thứ tự: nắp kênh một bên, các chốt bật ra (GDD v3.4 §5.6). Không mất gì.
                        _locked = 0;
                        for (int i = 0; i < 3; i++) Unlock(i);
                        b.Fail("Nắp kênh một bên, chốt bật ra. Sổ tay ghi: \"Lắp theo thứ tự ngược lại.\"");
                    }
                    Save(b);
                }
            }
            if (_drag && inp.PrimaryHeld && b.PointerOnPlane(out var w)) _crystal.transform.position = new Vector3(w.x + _grab.x, w.y + _grab.y, _crystal.transform.position.z);
            if (_drag && inp.PrimaryReleased)
            {
                _drag = false;
                var d = _crystal.transform.localPosition - Socket;
                if (new Vector2(d.x, d.y).magnitude < A.U(60f)) { _placed = true; Seat(); Save(b); b.Step(); b.Say("Tinh thể đã vào vỏ!"); }
                else { _crystal.transform.localPosition = Home; _crystal.transform.localScale = Vector3.one * HomeScale; }
            }
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_placed) { b.Fail("Lắp tinh thể vào vỏ trước."); return; }
            if (_locked < CoreLockOrder.Count) { b.Fail("Còn chốt chưa khóa."); return; }
            var fine = new FlagId(CoreFlags.FineCore);   // đặt trước khi tiêu CRA05 để lưu cùng lúc hoàn tất
            if (b.Inv.Available(new ItemId("CRA05"), CraftQuality.Fine) > 0) b.World.Set(fine); else b.World.Clear(fine);
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Lõi năng lượng đã được lắp."); b.OnTaskCompleted(Id); }
            else b.Fail("Chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R08: chỉnh công suất P và điều tiết K (bấm − / + dưới mỗi núm, bước 5), Enter chạy thử 5 giây; kim hai đồng hồ chỉ nhiệt và ổn định. Không hiện nghiệm.</summary>
    public sealed class R08Puzzle : IBayPuzzle, IGuided, IHasSideNote, IHasManualNote
    {
        const string Id = "R08";
        readonly Story.LocatorSlot _slot = new Story.LocatorSlot();
        Transform _needleH, _needleS, _knobP, _knobK; TextMesh _pText, _kText, _readout;
        int _p = CalibrationRules.PMin, _k = 50; float _run = -1f, _heat, _stab; int _cooling; bool _e, _fine, _com, _done;

        public string ManualNote => "QUY TẮC HIỆU CHỈNH\nTăng P làm tăng nhiệt. Tăng K làm giảm nhiệt, nhưng lệch vùng điều tiết sẽ giảm ổn định.\nCần: công suất P ≥ "
            + CalibrationRules.PRequired + ", nhiệt " + CalibrationRules.HMin + "–" + CalibrationRules.HMax + ", ổn định ≥ " + CalibrationRules.SMin
            + ".\nVạch xanh trên hai đồng hồ là vùng đạt.";

        // Các lần thử trước, cũ nhất ở đầu: giữ lại để so sánh khi chỉnh núm, lưu cùng tiến độ.
        const int KeepTries = 3;
        readonly List<(int p, int k, float h, float s)> _tries = new List<(int, int, float, float)>();

        public string Guide(RepairBay b)
        {
            if (_run >= 0f) return "Đang chạy thử, chờ kim ổn định…";
            float wait = b.CoolingLeft;
            return wait > 0f ? "Lõi đang nguội, còn " + Mathf.CeilToInt(wait) + " giây. Trong lúc chờ, chỉnh P và K bằng nút − / +."
                : "Chỉnh P và K bằng nút − / +, rồi nhấn THỬ. Quy tắc có trong sổ tay [M].";
        }

        public string SideNote
        {
            get
            {
                if (_done || _tries.Count == 0) return string.Empty;
                var sb = new System.Text.StringBuilder("Đã thử (nhiệt / ổn định):");
                foreach (var t in _tries) sb.Append("\nP ").Append(t.p).Append(" · K ").Append(t.k).Append(": ").Append(t.h.ToString("0.#")).Append(" / ").Append(t.s.ToString("0.#"));
                return sb.ToString();
            }
        }

        void Save(RepairBay b)
        {
            var inv = CultureInfo.InvariantCulture;
            var tries = new List<string>();
            foreach (var t in _tries) tries.Add(t.p.ToString(inv) + ":" + t.k.ToString(inv) + ":" + t.h.ToString("0.#", inv) + ":" + t.s.ToString("0.#", inv));
            b.Machine.SetProgress(Id, 1, _p.ToString(inv) + "," + _k.ToString(inv) + (tries.Count > 0 ? "," + string.Join(";", tries) : ""));
        }

        void LoadTries(string text)
        {
            foreach (var part in text.Split(';'))
            {
                var v = part.Split(':');
                if (v.Length == 4 && int.TryParse(v[0], out int p) && int.TryParse(v[1], out int k)
                    && float.TryParse(v[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float h) && float.TryParse(v[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float s)) _tries.Add((p, k, h, s));
            }
        }

        void ShowLast()
        {
            if (_tries.Count == 0) { _readout.text = "Nhiệt —  ·  Ổn định —"; return; }
            var t = _tries[_tries.Count - 1];
            _readout.text = "Nhiệt " + t.h.ToString("0.#") + "  ·  Ổn định " + t.s.ToString("0.#");
            ShowResult(t.h, t.s, 1f);
        }

        public void Build(RepairBay b, Transform root)
        {
            _e = b.World.IsSet(new FlagId(CoreFlags.SampleE));
            _fine = b.World.IsSet(new FlagId(CoreFlags.FineCore));
            _com = b.World.IsSet(new FlagId(CoreFlags.Com01B));

            _needleH = ModuleBoard.Gauge(root, "GaugeH", L.GaugeH, "Nhiệt H", CalibrationGauge.HZone, CalibrationGauge.HRange, CalibrationGauge.HRange.x);
            _needleS = ModuleBoard.Gauge(root, "GaugeS", L.GaugeS, "Ổn định S", CalibrationGauge.SZone, CalibrationGauge.SRange, CalibrationGauge.SRange.x);
            _knobP = ModuleBoard.Knob(root, "KnobP", L.KnobP, null, 0f);
            _knobK = ModuleBoard.Knob(root, "KnobK", L.KnobK, null, 0f);
            Step(b, root, "PDown", L.KnobP + new Vector2(-30f, 84f), 0, "−");
            Step(b, root, "PUp", L.KnobP + new Vector2(30f, 84f), 1, "+");
            Step(b, root, "KDown", L.KnobK + new Vector2(-30f, 84f), 2, "−");
            Step(b, root, "KUp", L.KnobK + new Vector2(30f, 84f), 3, "+");
            _pText = A.Text(root, "", L.P(L.KnobP + new Vector2(0f, 124f), 0.01f), 17f, A.Ink);
            _kText = A.Text(root, "", L.P(L.KnobK + new Vector2(0f, 124f), 0.01f), 17f, A.Ink);
            _readout = A.Text(root, "Nhiệt —  ·  Ổn định —", L.P(L.Meter, 0.01f), 14f, A.Sky);

            _done = b.Machine.IsCompleted(Id);
            var saved = b.Machine.PuzzleState(Id).Split(',');
            if (saved.Length >= 2) { int.TryParse(saved[0], out _p); int.TryParse(saved[1], out _k); }
            if (saved.Length >= 3) LoadTries(saved[2]);
            _p = Mathf.Clamp(_p, CalibrationRules.PMin, CalibrationRules.MaxPower(_e, _com));
            _k = Mathf.Clamp(_k, CalibrationRules.KMin, CalibrationRules.KMax);
            Refresh();
            if (_done) ShowResult(CalibrationRules.Heat(_p, _k), CalibrationRules.Stability(_p, _k, _e, _fine, _com), 1f);
            else ShowLast();
            _slot.Build(b, root);
        }

        static void Step(RepairBay b, Transform root, string name, Vector2 px, int index, string sign)
        {
            var go = Wires.Handle(b, root, name, L.P(px, -0.01f), "knob", index, A.U(19f));
            A.Circle(go.transform, "Face", Vector3.zero, 17f, A.Paper);
            A.Text(go.transform, sign, new Vector3(0f, A.U(2f), -0.01f), 22f, A.Ink);
        }

        void Refresh()
        {
            _pText.text = "P = " + _p; _kText.text = "K = " + _k;
            ModuleBoard.SetKnob(_knobP, Mathf.InverseLerp(CalibrationRules.PMin, CalibrationRules.PMax, _p));
            ModuleBoard.SetKnob(_knobK, Mathf.InverseLerp(CalibrationRules.KMin, CalibrationRules.KMax, _k));
        }

        void ShowResult(float h, float s, float t)
        {
            ModuleBoard.SetGauge(_needleH, Mathf.Lerp(CalibrationGauge.HRange.x, h, t), CalibrationGauge.HRange);
            ModuleBoard.SetGauge(_needleS, Mathf.Lerp(CalibrationGauge.SRange.x, s, t), CalibrationGauge.SRange);
        }

        public void Tick(RepairBay b)
        {
            if (_run >= 0f)
            {
                _run += Time.deltaTime;
                ShowResult(_heat, _stab, Mathf.SmoothStep(0f, 1f, _run / CalibrationRules.RunSeconds));
                if (_run < CalibrationRules.RunSeconds) { _readout.text = "Đang chạy thử… " + Mathf.CeilToInt(CalibrationRules.RunSeconds - _run) + " s"; return; }
                _run = -1f; Finish(b);
                return;
            }
            if (!_done) ShowCooling(b.CoolingLeft);
            if (_slot.Tick(b)) return;
            if (_done || b.Input == null || !b.Input.PrimaryPressed || !(b.Pick() is RepairPart p) || p.kind != "knob") return;
            int step = (p.index % 2 == 0 ? -1 : 1) * CalibrationRules.Step;
            if (p.index < 2) _p = Mathf.Clamp(_p + step, CalibrationRules.PMin, CalibrationRules.MaxPower(_e, _com));
            else _k = Mathf.Clamp(_k + step, CalibrationRules.KMin, CalibrationRules.KMax);
            b.Step();
            Save(b);
            Refresh();   // kim vẫn chỉ kết quả lần thử trước để còn so sánh
        }

        /// <summary>Máy đo đếm ngược lúc lõi nguội; hết giờ thì hiện lại kết quả lần thử trước.</summary>
        void ShowCooling(float left)
        {
            int seconds = Mathf.CeilToInt(left);
            if (seconds == _cooling) return;
            _cooling = seconds;
            if (seconds > 0) _readout.text = "LÀM NGUỘI: " + seconds + " giây"; else ShowLast();
        }

        void Finish(RepairBay b)
        {
            float h = _heat, s = _stab;
            _readout.text = "Nhiệt " + h.ToString("0.#") + "  ·  Ổn định " + s.ToString("0.#");
            if (!CalibrationRules.Passes(_p, _k, _e, _fine, _com))
            {
                var why = new List<string>();
                if (_p < CalibrationRules.PRequired) why.Add("công suất chưa đủ");
                if (h > CalibrationRules.HMax + 0.001f) why.Add("quá nóng"); else if (h < CalibrationRules.HMin - 0.001f) why.Add("chưa đủ nhiệt");
                if (s < CalibrationRules.SMin - 0.001f) why.Add("kém ổn định");
                _tries.Add((_p, _k, h, s));
                if (_tries.Count > KeepTries) _tries.RemoveAt(0);
                Save(b);
                b.Fail("Chưa đạt: " + string.Join(", ", why) + ".");
                _slot.OnRunFinished(b, false);
                return;
            }
            _slot.OnRunFinished(b, true);
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Lõi chạy ổn định!"); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }

        public void Confirm(RepairBay b)
        {
            if (_done || _run >= 0f || !_slot.CheckReady(b)) return;
            _heat = CalibrationRules.Heat(_p, _k);
            _stab = CalibrationRules.Stability(_p, _k, _e, _fine, _com);
            _run = 0f;
        }
    }
}
