using System.Collections.Generic;
using System.Globalization;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;
using F = SevenDays.Presentation.Repair.FlatPart;

namespace SevenDays.Presentation.Repair
{
    /// <summary>R21: kéo cảm biến hỏng ra khay → chọn cảm biến (băng tần 40–60, cổng N) kéo vào đế → Enter.</summary>
    public sealed class R21Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R21";
        static readonly Vector3 Mount = new Vector3(0f, 0.1f, -0.06f), Tray = new Vector3(1.2f, 0.2f, 0f);

        sealed class Sensor { public int band; public char port; public GameObject go; public Vector3 home; }
        List<Sensor> _sensors;
        GameObject _old; int _in = -1, _drag = -2; bool _removed, _done; Vector3 _grab;

        public string ManualNote => "Cảm biến tương thích: băng tần 40–60, cổng N.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            if (int.TryParse(b.Machine.PuzzleState(Id), out var saved)) _in = saved;
            _removed = _done || b.Machine.CurrentStep(Id) >= 1;

            F.Box(root, "Mount", Mount + new Vector3(0f, 0f, 0.09f), 0.62f, 0.36f, A.Recess);
            b.Label(root, "ĐẾ CẢM BIẾN · CỔNG N", Mount + new Vector3(0f, 0.32f, -0.05f), 0.016f);

            var basic = new[] { new Sensor { band = 50, port = 'N' }, new Sensor { band = 75, port = 'N' }, new Sensor { band = 50, port = 'M' } };
            int rot = Mathf.Abs(b.Seed % 3);
            _sensors = new List<Sensor> { basic[rot], basic[(rot + 1) % 3], basic[(rot + 2) % 3] };
            for (int i = 0; i < _sensors.Count; i++)
            {
                var s = _sensors[i];
                s.home = new Vector3((i - 1) * 0.68f, -0.4f, -0.06f);
                s.go = Wires.Handle(b, root, "Sensor_" + i, s.home, "sensor", i, 0.18f);
                F.Sensor(s.go.transform, false);
                b.Label(s.go.transform, "Băng " + s.band + " · " + s.port, new Vector3(0f, -0.24f, -0.1f), 0.014f);
            }
            if (_done) _in = _sensors.FindIndex(s => NavigationRules.SensorCompatible(s.band, s.port));
            if (_in >= _sensors.Count) _in = -1;
            if (_in >= 0) _sensors[_in].go.transform.localPosition = Mount;
            if (!_removed)
            {
                _old = Wires.Handle(b, root, "OldSensor", Mount, "old", 0, 0.2f);
                F.Sensor(_old.transform, true);
                b.Label(_old.transform, "hỏng", new Vector3(0f, -0.24f, -0.1f), 0.015f);
                b.Deco(root, "Tray", Tray + new Vector3(0f, 0f, 0.05f), new Vector3(0.45f, 0.3f, 0.04f), b.MatTarget);
                b.Label(root, "KHAY BỎ", Tray + new Vector3(0f, -0.23f, -0.05f), 0.015f);
            }
            if (!_done) b.Say(_removed ? "Chọn cảm biến tương thích, kéo vào đế, rồi Enter." : "Kéo cảm biến hỏng sang khay bỏ.");
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _removed ? 1 : 0, _in.ToString(CultureInfo.InvariantCulture));

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart part && b.PointerOnPlane(out var g))
            {
                if (part.kind == "old") { _drag = -1; _grab = _old.transform.position - g; }
                else if (part.kind == "sensor")
                {
                    if (!_removed) { b.Fail("Tháo cảm biến hỏng trước."); return; }
                    _drag = part.index; _grab = _sensors[_drag].go.transform.position - g;
                    if (_in == _drag) _in = -1;
                }
            }
            if (_drag == -2) return;
            var t = _drag == -1 ? _old.transform : _sensors[_drag].go.transform;
            if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
            if (!inp.PrimaryReleased) return;
            if (_drag == -1)
            {
                if (Vector2.Distance(t.localPosition, Tray) < 0.3f) { _removed = true; t.gameObject.SetActive(false); Save(b); b.Say("Đã tháo cảm biến hỏng. Chọn cảm biến tương thích."); }
                else t.localPosition = Mount;
            }
            else
            {
                var s = _sensors[_drag];
                if (Vector2.Distance(t.localPosition, Mount) >= 0.25f) t.localPosition = s.home;
                else if (s.port != 'N') { t.localPosition = s.home; b.Fail("Chân " + s.port + " không cắm được vào cổng N."); }
                else
                {
                    if (_in >= 0) _sensors[_in].go.transform.localPosition = _sensors[_in].home;
                    _in = _drag; t.localPosition = Mount;
                }
                Save(b);
            }
            _drag = -2;
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_removed || _in < 0) { b.Fail("Chưa có cảm biến trên đế."); return; }
            var s = _sensors[_in];
            if (!NavigationRules.SensorCompatible(s.band, s.port)) { b.Fail("Không tương thích — sai băng tần (không mất gì)."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Cảm biến bắt được tín hiệu."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R22: rà cắt mép thấu kính → rà đánh bóng → kéo vào khung → Enter.</summary>
    public sealed class R22Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R22";
        const int Edges = 12, Spots = 9;
        static readonly Vector3 Bench = new Vector3(-0.5f, -0.1f, -0.05f), Frame = new Vector3(0.9f, -0.1f, -0.02f);

        readonly GameObject[] _edges = new GameObject[Edges], _spots = new GameObject[Spots];
        GameObject _lens; WeldTrack _cut, _polish; bool _mounted, _done, _drag; Vector3 _grab;

        public string ManualNote => "Cắt hết phần thừa quanh mép, đánh bóng sạch các vệt mờ rồi mới lắp vào khung. Thấu kính gia công kỹ giúp lấy nét dễ hơn.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            var parts = b.Machine.PuzzleState(Id).Split(',');
            int cut = 0, polish = 0;
            if (parts.Length == 3) { int.TryParse(parts[0], out cut); int.TryParse(parts[1], out polish); _mounted = parts[2] == "1"; }
            if (_done) { cut = (1 << Edges) - 1; polish = (1 << Spots) - 1; _mounted = true; }
            _cut = new WeldTrack(Edges, cut); _polish = new WeldTrack(Spots, polish);

            F.Ring(root, "Frame", Frame + new Vector3(0f, 0f, 0.07f), 0.26f, 0.35f, A.Brass);
            for (int i = 0; i < 4; i++) { float a = (45f + 90f * i) * Mathf.Deg2Rad; F.Bolt(root, "FrameBolt", Frame + new Vector3(Mathf.Cos(a) * 0.305f, Mathf.Sin(a) * 0.305f, 0.06f), 0.025f, A.Wood); }
            F.Box(root, "Foot", Frame + new Vector3(0f, -0.33f, 0.08f), 0.4f, 0.1f, A.Wood);
            b.Label(root, "KHUNG", Frame + new Vector3(0f, -0.45f, -0.05f), 0.018f);
            _lens = Wires.Handle(b, root, "Lens", _mounted ? Frame : Bench, "lens", 0, 0.27f);
            F.Disc(_lens.transform, "Glass", new Vector3(0f, 0f, 0.02f), 0.255f, A.Sky);
            F.Disc(_lens.transform, "Core", new Vector3(0f, 0f, 0.012f), 0.17f, A.SkyPale, false);
            for (int i = 0; i < Edges; i++)
            {
                float a = i * Mathf.PI * 2f / Edges;
                _edges[i] = b.Deco(_lens.transform, "Edge_" + i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.3f, new Vector3(0.08f, 0.1f, 0.04f), b.MatPart);
                _edges[i].transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                _edges[i].SetActive(!_cut.IsWelded(i));
            }
            for (int i = 0; i < Spots; i++)
            {
                _spots[i] = F.Disc(_lens.transform, "Haze_" + i, SpotAt(i), 0.042f, A.Off, false);
                _spots[i].SetActive(!_polish.IsWelded(i));
            }
            if (!_done) b.Say(Hint());
        }

        static Vector3 SpotAt(int i) => new Vector3((i % 3 - 1) * 0.11f, (i / 3 - 1) * 0.11f, -0.03f);

        string Hint() => !_cut.Full ? "Giữ chuột rà quanh mép để cắt phần thừa." : !_polish.Full ? "Giữ chuột rà trên mặt kính để đánh bóng."
            : !_mounted ? "Kéo thấu kính vào khung." : "Enter để xác nhận.";

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _mounted ? 1 : 0, _cut.Mask + "," + _polish.Mask + "," + (_mounted ? 1 : 0));

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (!b.PointerOnPlane(out var w)) return;
            if (_cut.Full && _polish.Full)
            {
                if (inp.PrimaryPressed && b.Pick() is RepairPart p && p.kind == "lens") { _drag = true; _grab = _lens.transform.position - w; _mounted = false; }
                if (!_drag) return;
                var t = _lens.transform;
                if (inp.PrimaryHeld) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
                if (!inp.PrimaryReleased) return;
                _drag = false;
                if (Vector2.Distance(t.localPosition, Frame) < 0.15f) { t.localPosition = Frame; _mounted = true; b.Say("Đã vào khung. Enter để xác nhận."); }
                else t.localPosition = Bench;
                Save(b);
                return;
            }
            if (!inp.PrimaryHeld) return;
            var local = _lens.transform.InverseTransformPoint(w);
            bool cutting = !_cut.Full;
            var track = cutting ? _cut : _polish;
            var items = cutting ? _edges : _spots;
            for (int i = 0; i < items.Length; i++)
                if (!track.IsWelded(i) && Vector2.Distance(local, items[i].transform.localPosition) < (cutting ? 0.09f : 0.07f) && track.Weld(i))
                {
                    items[i].SetActive(false); Save(b);
                    if (track.Full) b.Say(Hint());
                }
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_mounted) { b.Fail("Chưa xong: " + Hint()); return; }
            bool fine = b.Inv.Available(new ItemId("CRA06"), CraftQuality.Fine) > 0;   // TryComplete ưu tiên bản kỹ
            var flag = new FlagId(NavigationRules.FineLensFlag);
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss))
            {
                if (fine) b.World.Set(flag); else b.World.Clear(flag);
                _done = true; b.Say("Thấu kính đã lắp."); b.OnTaskCompleted(Id);
            }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R23 (LV3): ba thanh trượt ngang, dọc, nét; đưa đốm tín hiệu vào tâm và làm nét rồi Enter.</summary>
    public sealed class R23Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R23";
        const float Left = -0.5f, Length = 1f, DotScale = 0.006f;
        static readonly Vector3 Screen = new Vector3(0f, 0.19f, 0f);
        static readonly string[] Names = { "NGANG", "DỌC", "NÉT" };

        readonly int[] _v = new int[3], _target = new int[3];
        readonly Transform[] _knobs = new Transform[3];
        Transform _dot; TextMesh _read; int _drag = -1; bool _fine, _done;

        public string ManualNote => "Đưa đốm tín hiệu vào giữa lưới ngắm, rồi chỉnh nét tới khi đốm gọn nhất. Cần độ nét từ "
            + (100 - NavigationRules.FocusTolerance(_fine)) + " % trở lên.";

        static float SliderY(int i) => -0.31f - i * 0.16f;

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            _fine = b.World.IsSet(new FlagId(NavigationRules.FineLensFlag));
            for (int i = 0; i < 3; i++) { _target[i] = NavigationRules.AimTarget(b.Seed, i); _v[i] = NavigationRules.AimStart(_target[i]); }
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == 3) for (int i = 0; i < 3; i++) int.TryParse(parts[i], out _v[i]);
            if (_done) for (int i = 0; i < 3; i++) _v[i] = _target[i];

            F.Box(root, "ScreenRim", Screen + new Vector3(0f, 0f, 0.08f), 0.8f, 0.78f, A.Brass, 0.08f);
            F.Box(root, "Screen", Screen + new Vector3(0f, 0f, 0.07f), 0.7f, 0.68f, A.ScreenBg, 0.04f);
            F.Stroke(root, "CrossH", Screen + new Vector3(-0.3f, 0f, 0.04f), Screen + new Vector3(0.3f, 0f, 0.04f), 0.01f, A.Teal);
            F.Stroke(root, "CrossV", Screen + new Vector3(0f, -0.3f, 0.04f), Screen + new Vector3(0f, 0.3f, 0.04f), 0.01f, A.Teal);
            for (int i = 1; i <= 2; i++) F.Ring(root, "Aim", Screen + new Vector3(0f, 0f, 0.045f), 0.1f * i, 0.1f * i + 0.008f, A.Teal);
            _dot = F.Unit(root, "Dot", true, A.Gold).transform;
            for (int i = 0; i < 3; i++)
            {
                b.Deco(root, "Track_" + i, new Vector3(0f, SliderY(i), 0.03f), new Vector3(Length, 0.025f, 0.02f), b.MatTarget);
                b.Label(root, Names[i], new Vector3(-0.78f, SliderY(i), -0.05f), 0.017f);
                var knob = Wires.Handle(b, root, "Slider_" + i, Vector3.zero, "slider", i, 0.07f);
                F.Box(knob.transform, "Cap", Vector3.zero, 0.07f, 0.12f, A.Accent);
                _knobs[i] = knob.transform;
            }
            _read = b.Label(root, "", new Vector3(0.95f, 0.2f, -0.05f), 0.018f);
            Refresh();
            if (!_done) b.Say("Kéo ba thanh trượt cho đốm vào tâm và thật nét, rồi Enter.");
        }

        void Refresh()
        {
            for (int i = 0; i < 3; i++) _knobs[i].localPosition = new Vector3(Left + Length * _v[i] / 100f, SliderY(i), -0.03f);
            int blur = Mathf.Abs(_v[2] - _target[2]);
            float size = 0.05f + Mathf.Min(blur, 60) * 0.004f;
            float edge = Mathf.Max(0f, 0.34f - size * 0.5f);   // đốm nằm trọn trong màn ngắm
            float x = Mathf.Clamp((_v[0] - _target[0]) * DotScale, -edge, edge), y = Mathf.Clamp((_v[1] - _target[1]) * DotScale, -edge, edge);
            _dot.localPosition = Screen + new Vector3(x, y, 0f);
            _dot.localScale = new Vector3(size, size, 1f);
            _read.text = "Độ nét " + Mathf.Max(0, 100 - blur) + " %";
        }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart p && p.kind == "slider") _drag = p.index;
            if (_drag < 0) return;
            if (inp.PrimaryHeld && b.PointerOnPlane(out var w))
            {
                float x = _knobs[_drag].parent.InverseTransformPoint(w).x;
                _v[_drag] = Mathf.Clamp(Mathf.RoundToInt((x - Left) / Length * 100f), 0, 100);
                Refresh();
            }
            if (inp.PrimaryReleased) { _drag = -1; b.Machine.SetProgress(Id, 1, _v[0] + "," + _v[1] + "," + _v[2]); }
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!NavigationRules.Aimed(_v[0], _v[1], _target[0], _target[1])) { b.Fail("Tín hiệu còn lệch tâm (thử lại không mất gì)."); return; }
            if (!NavigationRules.Focused(_v[2], _target[2], _fine)) { b.Fail("Hình còn mờ — chỉnh nét thêm (thử lại không mất gì)."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Tín hiệu rõ và đúng hướng."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R24 (LV3): cắm đồng hồ vào bộ thu → chỉnh tần số và pha cho sóng trùng tín hiệu gốc → Enter.</summary>
    public sealed class R24Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R24";
        const int Points = 48;
        const float WaveWidth = 1.8f, Amplitude = 0.1f, RefY = 0.33f, NowY = 0.02f;
        static readonly Vector3 Port = new Vector3(0f, -0.55f, -0.05f), Home = new Vector3(-1.2f, -0.55f, -0.06f);

        readonly Transform[] _now = new Transform[Points];
        GameObject _clock, _controls; TextMesh _read; int _frequency, _phase; bool _linked, _done, _drag; Vector3 _grab;

        public string ManualNote => "Cắm đồng hồ vào bộ thu. Đường trên là tín hiệu gốc lưu trong đồng hồ; chỉnh tần số (độ dày sóng) và pha (vị trí sóng) cho đường dưới trùng khít.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            _frequency = NavigationRules.MinFrequency; _phase = 0;
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == 2) { int.TryParse(parts[0], out _frequency); int.TryParse(parts[1], out _phase); }
            _linked = _done || b.Machine.CurrentStep(Id) >= 1;
            if (_done) { _frequency = NavigationRules.TargetFrequency(b.Seed); _phase = NavigationRules.TargetPhase(b.Seed); }

            F.Box(root, "Port", Port + new Vector3(0f, 0f, 0.08f), 0.36f, 0.27f, A.Recess);
            _clock = Wires.Handle(b, root, "Clock", _linked ? Port : Home, "clock", 0, 0.14f);
            F.Box(_clock.transform, "Strap", new Vector3(0f, 0f, 0.008f), 0.1f, 0.25f, A.Wood);
            F.Disc(_clock.transform, "Case", Vector3.zero, 0.095f, A.Gold);
            F.Disc(_clock.transform, "Face", new Vector3(0f, 0f, -0.005f), 0.07f, A.Paper);
            F.Stroke(_clock.transform, "Hour", new Vector3(0f, 0f, -0.01f), new Vector3(-0.025f, 0.03f, -0.01f), 0.012f, A.Ink);
            F.Stroke(_clock.transform, "Minute", new Vector3(0f, 0f, -0.01f), new Vector3(0.04f, 0.025f, -0.01f), 0.009f, A.Ink);
            b.Label(_clock.transform, "ĐỒNG HỒ", new Vector3(0f, -0.18f, -0.02f), 0.014f);

            _controls = new GameObject("Controls");
            _controls.transform.SetParent(root, false);
            var c = _controls.transform;
            var reference = new Transform[Points];
            F.Box(c, "WaveRim", new Vector3(0f, 0.19f, 0.08f), 2f, 0.64f, A.Brass, 0.06f);
            F.Box(c, "WaveScreen", new Vector3(0f, 0.19f, 0.07f), 1.92f, 0.56f, A.ScreenBg, 0.04f);
            for (int i = 0; i < Points; i++)
            {
                reference[i] = F.Disc(c, "Ref", Vector3.zero, 0.015f, A.Mint, false).transform;
                _now[i] = F.Disc(c, "Now", Vector3.zero, 0.015f, A.Accent, false).transform;
            }
            Plot(reference, RefY, NavigationRules.TargetFrequency(b.Seed), NavigationRules.TargetPhase(b.Seed));
            b.Label(c, "GỐC", new Vector3(-1.13f, RefY, -0.05f), 0.018f);
            b.Label(c, "MÁY", new Vector3(-1.13f, NowY, -0.05f), 0.018f);
            // gắn Handle trực tiếp dưới gốc workspace để kiểm thử tìm theo tên
            Button(b, root, "FreqDown", -0.95f, "−", 0); Button(b, root, "FreqUp", -0.45f, "+", 1);
            Button(b, root, "PhaseDown", 0.45f, "−", 2); Button(b, root, "PhaseUp", 0.95f, "+", 3);
            b.Label(c, "TẦN SỐ", new Vector3(-0.7f, -0.3f, -0.05f), 0.0125f);
            b.Label(c, "PHA", new Vector3(0.7f, -0.3f, -0.05f), 0.0125f);
            _read = b.Label(c, "", new Vector3(0f, -0.3f, -0.05f), 0.018f);
            _root = root;
            ShowControls();
            Refresh();
            if (!_done) b.Say(_linked ? "Chỉnh tần số và pha cho hai sóng trùng nhau, rồi Enter." : "Kéo đồng hồ vào cổng của bộ thu.");
        }

        Transform _root;

        static void Button(RepairBay b, Transform root, string name, float x, string text, int index)
            => Cooling.Button(b, root, name, new Vector3(x, -0.3f, 0f), new Vector2(0.2f, 0.16f), text, "tune", index, b.MatTarget);

        void ShowControls()
        {
            _controls.SetActive(_linked);
            foreach (var n in new[] { "FreqDown", "FreqUp", "PhaseDown", "PhaseUp" }) _root.Find(n).gameObject.SetActive(_linked);
        }

        static void Plot(Transform[] dots, float y, int frequency, int phase)
        {
            float cycles = frequency / 15f;
            for (int i = 0; i < dots.Length; i++)
            {
                float t = i / (float)(dots.Length - 1);
                float s = Mathf.Sin(t * cycles * Mathf.PI * 2f + phase * Mathf.Deg2Rad);
                dots[i].localPosition = new Vector3((t - 0.5f) * WaveWidth, y + s * Amplitude, 0f);
            }
        }

        void Refresh()
        {
            Plot(_now, NowY, _frequency, _phase);
            _read.text = _frequency + " Hz · " + _phase + "°";
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _linked ? 1 : 0, _frequency + "," + _phase);

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (!_linked)
            {
                if (inp.PrimaryPressed && b.Pick() is RepairPart p && p.kind == "clock" && b.PointerOnPlane(out var g)) { _drag = true; _grab = _clock.transform.position - g; }
                if (!_drag) return;
                var t = _clock.transform;
                if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
                if (!inp.PrimaryReleased) return;
                _drag = false;
                if (Vector2.Distance(t.localPosition, Port) < 0.2f) { t.localPosition = Port; _linked = true; ShowControls(); Save(b); b.Say("Đã kết nối. Chỉnh tần số và pha cho hai sóng trùng nhau."); }
                else t.localPosition = Home;
                return;
            }
            if (!inp.PrimaryPressed || !(b.Pick() is RepairPart part) || part.kind != "tune") return;
            int step = part.index % 2 == 0 ? -1 : 1;
            if (part.index < 2) _frequency = Mathf.Clamp(_frequency + step * NavigationRules.FrequencyStep, NavigationRules.MinFrequency, NavigationRules.MaxFrequency);
            else _phase = (_phase + step * NavigationRules.PhaseStep + 360) % 360;
            Refresh(); Save(b);
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_linked) { b.Fail("Chưa cắm đồng hồ."); return; }
            if (!NavigationRules.InSync(_frequency, _phase, b.Seed)) { b.Fail("Hai tín hiệu chưa trùng (thử lại không mất gì)."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Tọa độ gốc được xác nhận."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }
}
