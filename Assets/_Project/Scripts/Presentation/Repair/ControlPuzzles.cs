using System.Collections.Generic;
using System.Globalization;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;
using L = SevenDays.Presentation.Repair.PanelLayout;

namespace SevenDays.Presentation.Repair
{
    // M05 · Bảng điều khiển (hình M05): màn hình trên trái, đế chip và núm trên phải, sáu công tắc A–F dưới trái,
    // ba nút ký hiệu và cần nguồn dưới phải.

    /// <summary>R17: bấm tháo hai công tắc cháy sém → kéo công tắc mới (COM03) vào hai đế trống → Enter.</summary>
    public sealed class R17Puzzle : IBayPuzzle, IGuided, IHasManualNote
    {
        const string Id = "R17";
        const int Sockets = 6;

        readonly GameObject[] _old = new GameObject[2], _new = new GameObject[2], _lamp = new GameObject[2];
        readonly int[] _at = { -1, -1 };
        int[] _bad; int _removed, _drag = -1; bool _done; Vector3 _grab;

        public string ManualNote => "Hai công tắc hỏng có vỏ cháy sém. Tháo cả hai rồi lắp công tắc mới vào đúng đế trống.";

        static Vector3 Socket(int i) => L.P(L.Switch(i), -0.005f);
        static Vector3 Home(int i) => L.P(L.SpareSwitch(i), -0.03f);

        public string Guide(RepairBay b)
            => _removed != 3 ? "Bấm vào hai công tắc cháy sém để tháo." : _at[0] < 0 || _at[1] < 0 ? "Kéo công tắc mới vào hai đế trống." : "Nhấn THỬ để kiểm tra.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            _bad = ModuleBoard.BrokenSwitches(b.Seed);
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == 3) { int.TryParse(parts[0], out _removed); int.TryParse(parts[1], out _at[0]); int.TryParse(parts[2], out _at[1]); }
            if (_done) { _removed = 3; _at[0] = _bad[0]; _at[1] = _bad[1]; }

            for (int i = 0; i < Sockets; i++)
            {
                if (i == _bad[0] || i == _bad[1]) continue;
                ModuleBoard.Switch(root, "Good_" + i, L.P(L.Switch(i), 0.01f), true, false);
                ModuleBoard.Lamp(root, i, true, "Lamp_" + i);
            }
            for (int k = 0; k < 2; k++)
            {
                _lamp[k] = ModuleBoard.Lamp(root, _bad[k], false, "Lamp_" + _bad[k]);
                _old[k] = Wires.Handle(b, root, "Broken_" + k, Socket(_bad[k]), "broken", k, A.U(40f));
                ModuleBoard.Switch(_old[k].transform, "Body", Vector3.zero, false, true);
                _old[k].SetActive((_removed & (1 << k)) == 0);
                _new[k] = Wires.Handle(b, root, "Spare_" + k, _at[k] >= 0 ? Socket(_at[k]) : Home(k), "spare", k, A.U(40f));
                ModuleBoard.Switch(_new[k].transform, "Body", Vector3.zero, true, false);
            }
            A.Text(root, "CÔNG TẮC MỚI", A.At(745f, 471f, 0.01f), 12f, A.InkSoft);
            RefreshLamps();
        }

        void RefreshLamps()
        {
            for (int k = 0; k < 2; k++)
                A.Tint(_lamp[k], _at[0] == _bad[k] || _at[1] == _bad[k] ? A.Ok : A.Off);
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _removed == 3 ? 1 : 0, _removed + "," + _at[0] + "," + _at[1]);

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart p)
            {
                if (p.kind == "broken") { _removed |= 1 << p.index; _old[p.index].SetActive(false); b.Step(); Save(b); return; }
                if (p.kind == "spare" && b.PointerOnPlane(out var g)) { _drag = p.index; _grab = _new[_drag].transform.position - g; _at[_drag] = -1; RefreshLamps(); }
            }
            if (_drag < 0) return;
            var t = _new[_drag].transform;
            if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
            if (!inp.PrimaryReleased) return;
            int slot = -1;
            for (int i = 0; i < 2; i++)
            {
                var d = t.localPosition - Socket(_bad[i]);
                if (new Vector2(d.x, d.y).magnitude < A.U(40f)) slot = i;
            }
            if (slot >= 0 && (_removed & (1 << slot)) != 0 && _at[1 - _drag] != _bad[slot]) { _at[_drag] = _bad[slot]; t.localPosition = Socket(_bad[slot]); b.Step(); }
            else
            {
                if (slot >= 0 && (_removed & (1 << slot)) == 0) b.Fail("Tháo công tắc hỏng ở đế đó trước.");
                t.localPosition = Home(_drag);
            }
            _drag = -1; RefreshLamps(); Save(b);
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (_at[0] < 0 || _at[1] < 0) { b.Fail("Còn đế công tắc trống."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Hai công tắc mới phản hồi tốt."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R18: mở nắp khe → gỡ chip cháy → chọn chip đúng giao thức, xoay đúng hướng, kéo vào đế → Enter.</summary>
    public sealed class R18Puzzle : IBayPuzzle, IGuided, IHasManualNote
    {
        const string Id = "R18";
        const float HomeScale = 0.9f;
        static Vector3 Socket => L.P(L.ChipSocket, -0.01f);

        sealed class Chip { public string protocol; public bool burnt; public string variant = ""; public int turns; public GameObject go, label; public Transform body; public Vector3 home; }
        List<Chip> _chips;
        GameObject _cover, _old, _rotate; int _stage, _in = -1, _sel = -1, _drag = -1; bool _done; Vector3 _grab;

        public string ManualNote => "Chip phải dùng giao thức C2 và còn tốt. Chấm chân số 1 trên chip trùng chấm trắng ở góc trên trái của đế. Loại B (nếu có): núm hiệu chỉnh dễ hơn nhưng chạy thử lâu hơn.";

        public string Guide(RepairBay b)
            => _stage == 0 ? "Bấm nắp để mở khe chip." : _stage == 1 ? "Bấm chip cháy để gỡ ra."
             : _in < 0 ? "Chọn một chip dự phòng rồi kéo vào đế. Loại chip đúng có trong sổ tay [M]." : "Bấm XOAY cho chấm trắng về góc trên trái, rồi nhấn THỬ.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            bool usedB = b.World.IsSet(new FlagId(ControlRules.Com04BFlag));
            var basic = new[] { new Chip { protocol = "C2" }, new Chip { protocol = "C1" }, new Chip { protocol = "C2", burnt = true } };
            int rot = Mathf.Abs(b.Seed % 3);
            _chips = new List<Chip> { basic[rot], basic[(rot + 1) % 3], basic[(rot + 2) % 3] };
            if (b.Inv.Available(new ItemId("COM04"), ControlRules.ChipVariantB) > 0 || (_done && usedB))
                _chips.Add(new Chip { protocol = "C2", variant = ControlRules.ChipVariantB });
            for (int i = 0; i < _chips.Count; i++) _chips[i].turns = 1 + (Mathf.Abs(b.Seed) + i) % 3;

            _stage = b.Machine.CurrentStep(Id);   // 0 đóng nắp, 1 đã mở, 2 đã gỡ chip cháy
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == _chips.Count + 1)
            {
                int.TryParse(parts[0], out _in);
                for (int i = 0; i < _chips.Count; i++) int.TryParse(parts[i + 1], out _chips[i].turns);
            }
            if (_done)
            {
                _stage = 2;
                _in = _chips.FindIndex(c => ControlRules.ChipCompatible(c.protocol, c.burnt) && c.variant == (usedB ? ControlRules.ChipVariantB : ""));
                if (_in >= 0) _chips[_in].turns = 0;
            }
            if (_in >= _chips.Count) _in = -1;

            A.Text(root, "CHIP DỰ PHÒNG", A.At(744f, 266f, 0.01f), 15f, A.InkSoft);
            for (int i = 0; i < _chips.Count; i++)
            {
                var c = _chips[i];
                c.home = L.P(L.SpareChip(i), -0.02f);
                c.go = Wires.Handle(b, root, "Chip_" + i, c.home, "chip", i, A.U(42f));
                var shape = ModuleBoard.Chip(c.go.transform, "Shape", Vector3.zero, c.protocol, c.burnt, c.turns);
                c.body = shape.transform.Find("Body");
                c.label = A.Text(c.go.transform, (c.burnt ? "cháy" : "tốt") + (c.variant == "" ? "" : " · " + c.variant), new Vector3(0f, A.U(-54f), -0.01f), 17f, A.Ink).gameObject;
                c.go.transform.localScale = Vector3.one * HomeScale;
            }
            if (_in >= 0) Seat(_chips[_in]);

            _old = Wires.Handle(b, root, "OldChip", Socket, "old", 0, A.U(45f));
            ModuleBoard.Chip(_old.transform, "Shape", Vector3.zero, "C2", true, 0);
            _old.SetActive(_stage == 1);   // chữ trên chip không bị nắp che (TextMesh luôn vẽ trên cùng) nên chỉ hiện khi đã mở nắp
            _cover = Wires.Handle(b, root, "Cover", Socket + new Vector3(0f, 0f, -0.02f), "cover", 0, A.U(60f));
            ModuleBoard.Cover(_cover.transform, Vector3.zero);
            _cover.SetActive(_stage == 0);
            _rotate = Wires.Handle(b, root, "Rotate", L.P(L.RotateButton, -0.01f), "rotate", 0, A.U(40f));
            A.Rect(_rotate.transform, "Face", Vector3.zero, 108f, 38f, A.Paper, 10f);
            A.Text(_rotate.transform, "XOAY 90°", new Vector3(0f, 0f, -0.01f), 14f, A.Ink);
            _rotate.SetActive(_stage == 2 && !_done);
        }

        static void Seat(Chip c) { c.label.SetActive(false); c.go.transform.localPosition = Socket; c.go.transform.localScale = Vector3.one; }
        static void Unseat(Chip c) { c.label.SetActive(true); c.go.transform.localPosition = c.home; c.go.transform.localScale = Vector3.one * HomeScale; }

        void Save(RepairBay b)
        {
            var s = _in.ToString(CultureInfo.InvariantCulture);
            foreach (var c in _chips) s += "," + c.turns;
            b.Machine.SetProgress(Id, _stage, s);
        }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart p)
            {
                if (p.kind == "cover") { _stage = 1; _cover.SetActive(false); _old.SetActive(true); b.Step(); Save(b); return; }
                if (p.kind == "old") { _stage = 2; _old.SetActive(false); _rotate.SetActive(true); b.Step(); Save(b); return; }
                if (p.kind == "rotate")
                {
                    int target = _sel >= 0 ? _sel : _in;
                    if (target < 0) { b.Fail("Bấm chọn một chip trước."); return; }
                    var c = _chips[target];
                    c.turns = (c.turns + 1) % 4; c.body.localRotation = Quaternion.Euler(0f, 0f, -90f * c.turns); Save(b);
                    return;
                }
                if (p.kind == "chip")
                {
                    _sel = p.index;
                    if (_stage < 2) { b.Fail("Mở khe và gỡ chip cháy trước."); return; }
                    if (b.PointerOnPlane(out var g)) { _drag = p.index; _grab = _chips[_drag].go.transform.position - g; if (_in == _drag) _in = -1; }
                }
            }
            if (_drag < 0) return;
            var t = _chips[_drag].go.transform;
            if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
            if (!inp.PrimaryReleased) return;
            var d = t.localPosition - Socket;
            if (new Vector2(d.x, d.y).magnitude < A.U(55f))
            {
                if (_in >= 0 && _in != _drag) Unseat(_chips[_in]);
                _in = _drag; Seat(_chips[_drag]); b.Step();
            }
            else Unseat(_chips[_drag]);
            _drag = -1; Save(b);
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (_stage < 2 || _in < 0) { b.Fail("Chưa có chip trong đế."); return; }
            var c = _chips[_in];
            if (!ControlRules.ChipCompatible(c.protocol, c.burnt)) { b.Fail(c.burnt ? "Chip cháy, không phản hồi (không mất gì)." : "Sai giao thức (không mất gì)."); return; }
            if (c.turns != 0) { b.Fail("Sai hướng — chấm chân số 1 chưa khớp chấm trên đế."); return; }
            var flag = new FlagId(ControlRules.Com04BFlag);
            if (c.variant == ControlRules.ChipVariantB) b.World.Set(flag); else b.World.Clear(flag);
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss, c.variant)) { _done = true; _rotate.SetActive(false); b.Say("Chip khởi động."); b.OnTaskCompleted(Id); }
            else { b.World.Clear(flag); b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss)); }
        }
    }

    /// <summary>
    /// R19 (GDD v3.4 §5.5, §5.8): gạt sáu công tắc A–F theo năm luật trong BOOK02, Enter kiểm tra. Sai thì báo luật đầu tiên bị vi phạm.
    /// Cạnh công tắc E dán mảnh giấy chữ Casper "E chập rồi. Đừng bật."; bật E thì tia lửa, cả sáu công tắc tự gạt xuống.
    /// </summary>
    public sealed class R19Puzzle : IBayPuzzle, IGuided, IHasManualNote
    {
        const string Id = "R19";
        static readonly FlagId NoteSeen = new FlagId("Bark_R19Note");
        readonly GameObject[] _switches = new GameObject[ControlRules.SwitchCount];
        readonly GameObject[] _lamps = new GameObject[ControlRules.SwitchCount];
        TextMesh _screen;
        int _mask; bool _done;

        public string ManualNote => "Sổ tay bảng điều khiển: năm luật của bảng công tắc (khối cam ở trên là bật):\n1. A bật.\n2. B và C khác trạng thái.\n3. D giống B.\n4. F giống A.\n5. Đúng bốn công tắc bật.";

        public string Guide(RepairBay b) => "Gạt công tắc theo năm luật trong sổ tay [M], rồi nhấn THỬ.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            int.TryParse(b.Machine.PuzzleState(Id), out _mask);
            if (_done) _mask = ModuleBoard.SwitchMask(b);   // đã xong: dựng lại một nghiệm hợp lệ
            for (int i = 0; i < ControlRules.SwitchCount; i++)
            {
                var h = Wires.Handle(b, root, "Switch_" + i, L.P(L.Switch(i), -0.005f), "switch", i, A.U(40f));
                _switches[i] = ModuleBoard.Switch(h.transform, "Body", Vector3.zero, false, false);
                _lamps[i] = ModuleBoard.Lamp(root, i, false, "Lamp_" + i);
            }
            // Mảnh giấy dán cạnh công tắc E.
            var e = L.Switch(ControlRules.ShortedSwitch);
            var note = A.Rect(root, "Note", A.At(e.x + 42f, 300f, 0.01f), 118f, 42f, A.Paper, 3f, 2f);
            note.transform.localRotation = Quaternion.Euler(0f, 0f, -4f);
            A.Text(note.transform, "E chập rồi.\nĐừng bật.", new Vector3(0f, 0f, -0.01f), 11f, A.InkSoft);
            _screen = A.Text(root, "", L.P(L.ScreenPos, 0.01f), 40f, A.Clay);
            Refresh();
            if (_done) return;
            if (b.World.Set(NoteSeen)) b.Toast(StoryIds.R19Note, 8f);   // Nolan nói về tờ giấy (§4.1)
        }

        void Refresh()
        {
            for (int i = 0; i < ControlRules.SwitchCount; i++)
            {
                bool on = (_mask & (1 << i)) != 0;
                ModuleBoard.SetSwitch(_switches[i], on);
                A.Tint(_lamps[i], on ? A.Ok : A.Off);
            }
            _screen.text = _done ? "CONFIG OK" : "CONFIG LOST";
            _screen.color = _done ? A.Mint : A.Clay;
        }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null || !b.Input.PrimaryPressed || !(b.Pick() is RepairPart p) || p.kind != "switch") return;
            int before = _mask;
            _mask = ControlRules.Toggle(_mask, p.index);
            if (p.index == ControlRules.ShortedSwitch && (before & (1 << p.index)) == 0) b.Fail("Tia lửa! Cả sáu công tắc tự gạt xuống.");
            else b.Step();
            Refresh();
            b.Machine.SetProgress(Id, 1, _mask.ToString(CultureInfo.InvariantCulture));
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            int rule = ControlRules.FirstBrokenRule(_mask);
            if (rule != 0) { b.Fail($"LUẬT {rule} KHÔNG THỎA"); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; Refresh(); b.Say("CONFIG OK"); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R20 (LV3): kéo xoay núm về quanh 50, bấm ba ký hiệu đúng thứ tự (hiện trên màn hình), Enter chạy thử; cần nguồn kéo lên theo thời gian thử.</summary>
    public sealed class R20Puzzle : IBayPuzzle, IGuided, IHasManualNote
    {
        const string Id = "R20";

        Transform _pointer, _slider, _seqRoot; TextMesh _value, _status, _online;
        string _seq = "", _shown; int _knob; float _elapsed = -1f; bool _turning, _chipB, _done, _aborted;

        public string ManualNote => "Núm về " + ControlRules.KnobTarget + " ± " + ControlRules.KnobTolerance(_chipB)
            + ". Chuỗi ký hiệu: ○ đứng sau △, □ đứng sau ○. Chạy thử " + ControlRules.TestSeconds(_chipB).ToString("0") + " giây.";

        public string Guide(RepairBay b)
            => _elapsed >= 0f ? "Đang chạy thử…" : _aborted ? "Lượt chạy thử bị ngắt. Nhấn THỬ để chạy lại từ đầu."
             : _seq.Length < 3 ? "Xoay núm và bấm ba ký hiệu theo quy tắc trong sổ tay [M]." : "Chỉnh núm rồi nhấn THỬ. Muốn nhập lại ký hiệu thì bấm XÓA.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            _chipB = b.World.IsSet(new FlagId(ControlRules.Com04BFlag));
            _knob = b.Seed % 2 == 0 ? 10 : 90;
            _aborted = false;   // rời khoang hoặc đổi việc giữa lượt chạy thử thì phải thử lại từ đầu (BUG-19); núm và ký hiệu giữ nguyên
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == 3)
            {
                int.TryParse(parts[0], out _knob); _seq = parts[1];
                _aborted = !_done && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var ran) && ran >= 0f;
            }
            if (_done) { _knob = ControlRules.KnobTarget; _seq = "012"; _elapsed = -1f; }

            Wires.Handle(b, root, "Knob", L.P(L.Knob, -0.01f), "knob", 0, A.U(64f));
            _pointer = ModuleBoard.Knob(root, "KnobFace", L.Knob, null, 0f, 62f);
            _value = A.Text(root, "", A.At(L.Knob.x, 84f, 0.01f), 20f, A.Ink);

            int rot = Mathf.Abs(b.Seed % 3);
            for (int i = 0; i < 3; i++)
            {
                int sym = (i + 1 + rot) % 3;
                var key = Wires.Handle(b, root, "Symbol_" + sym, L.P(L.SymbolButton(i), -0.01f), "symbol", sym, A.U(34f));
                A.Rect(key.transform, "Face", Vector3.zero, 64f, 64f, A.Paper, 10f);
                A.Symbol(key.transform, "Icon", new Vector3(0f, 0f, -0.006f), sym, 38f, A.Ink);
            }
            var clear = Wires.Handle(b, root, "Clear", A.At(748f, 502f, -0.01f), "clear", 0, A.U(22f));
            A.Rect(clear.transform, "Face", Vector3.zero, 92f, 34f, A.Paper, 10f);
            A.Text(clear.transform, "XÓA", new Vector3(0f, 0f, -0.01f), 15f, A.Ink);

            _slider = ModuleBoard.Slider(root, 0f);
            _seqRoot = new GameObject("Sequence").transform; _seqRoot.SetParent(root, false);
            _status = A.Text(root, "", A.At(L.ScreenPos.x, 236f, 0.01f), 16f, A.Paper);
            _online = A.Text(root, "ONLINE", L.P(L.ScreenPos, 0.01f), 44f, A.Sky);
            Refresh();
            if (_aborted) Save(b);
        }

        void Refresh()
        {
            ModuleBoard.SetKnob(_pointer, _knob / 100f);
            _value.text = _knob.ToString(CultureInfo.InvariantCulture);
            ModuleBoard.SetSlider(_slider, _done ? 1f : _elapsed >= 0f ? _elapsed / ControlRules.TestSeconds(_chipB) : 0f);

            _online.gameObject.SetActive(_done);
            _seqRoot.gameObject.SetActive(!_done);
            if (_shown != _seq) RebuildSequence();
            _status.text = _done ? "" : _elapsed >= 0f ? "Đang chạy thử… " + Mathf.Max(0f, ControlRules.TestSeconds(_chipB) - _elapsed).ToString("0") + " giây" : "Nhập chuỗi ký hiệu";
        }

        /// <summary>Ba ô ký hiệu trên màn hình; chỉ dựng lại khi chuỗi đổi.</summary>
        void RebuildSequence()
        {
            _shown = _seq;
            for (int i = _seqRoot.childCount - 1; i >= 0; i--) Object.Destroy(_seqRoot.GetChild(i).gameObject);
            for (int i = 0; i < 3; i++)
            {
                var at = A.At(L.ScreenPos.x - 90f + i * 90f, 150f, 0.01f);
                if (i < _seq.Length) A.Symbol(_seqRoot, "Slot_" + i, at, _seq[i] - '0', 52f, A.Sky, 6f);
                else A.Segment(_seqRoot, "Blank_" + i, at + new Vector3(A.U(-22f), A.U(-26f), 0f), at + new Vector3(A.U(22f), A.U(-26f), 0f), 5f, A.Off);
            }
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, 1, _knob + "," + _seq + "," + _elapsed.ToString("R", CultureInfo.InvariantCulture));

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (_elapsed >= 0f)
            {
                _elapsed += Time.deltaTime;   // Tick không chạy khi mở manual nên thời gian thử cũng dừng
                if (_elapsed >= ControlRules.TestSeconds(_chipB)) Finish(b);
                else Refresh();
                return;
            }
            if (inp.PrimaryPressed && b.Pick() is RepairPart p)
            {
                if (p.kind == "knob") _turning = true;
                else if (p.kind == "symbol" && _seq.Length < 3) { _seq += p.index.ToString(CultureInfo.InvariantCulture); b.Step(); Refresh(); Save(b); }
                else if (p.kind == "clear") { _seq = ""; Refresh(); Save(b); }
            }
            if (!_turning) return;
            if (inp.PrimaryHeld && b.PointerOnPlane(out var w))
            {
                var c = _pointer.position;
                float angle = Vector2.SignedAngle(Vector2.up, new Vector2(w.x - c.x, w.y - c.y));   // 0 = thẳng lên = 50
                _knob = Mathf.Clamp(Mathf.RoundToInt((135f - angle) / 2.7f), 0, 100);
                Refresh();
            }
            if (inp.PrimaryReleased) { _turning = false; Save(b); }
        }

        void Finish(RepairBay b)
        {
            _elapsed = -1f;
            bool knobOk = ControlRules.KnobWithin(_knob, _chipB), seqOk = ControlRules.SymbolsCorrect(_seq);
            if (!knobOk || !seqOk) { Refresh(); Save(b); b.Fail((!knobOk ? ControlRules.VoltageError(_knob, _chipB) + " — chỉnh lại núm. " : "") + (!seqOk ? "Bộ điều khiển từ chối chuỗi ký hiệu." : "")); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; Refresh(); b.Say("Màn hình điều khiển hiện ONLINE."); b.OnTaskCompleted(Id); }
            else { Refresh(); Save(b); b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss)); }
        }

        public void Confirm(RepairBay b)
        {
            if (_done || _elapsed >= 0f) return;
            if (_seq.Length < 3) { b.Fail("Nhập đủ ba ký hiệu trước."); return; }
            _turning = false; _aborted = false; _elapsed = 0f; Refresh(); Save(b);
        }
    }
}
