using System.Collections.Generic;
using System.Globalization;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;
using F = SevenDays.Presentation.Repair.FlatPart;

namespace SevenDays.Presentation.Repair
{
    static class Cooling
    {
        /// <summary>Nút bấm có hình khối và nhãn.</summary>
        public static GameObject Button(RepairBay b, Transform root, string name, Vector3 pos, Vector2 size, string text, string kind, int index, Material mat)
        {
            var h = Wires.Handle(b, root, name, pos, kind, index, Mathf.Max(0.09f, size.y * 0.8f));
            b.Deco(h.transform, "Face", new Vector3(0f, 0f, 0.04f), new Vector3(size.x, size.y, 0.04f), mat);
            if (text.Length > 0) b.Label(h.transform, text, new Vector3(0f, 0f, -0.08f), 0.015f);
            return h;
        }
    }

    /// <summary>R13: giữ chuột trên van xả → rà lau cặn bám → kéo ba cục cặn vào khay → Enter.</summary>
    public sealed class R13Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R13";
        const int Spots = 16;
        const float DrainSeconds = 1.5f;
        static readonly Vector3 Tray = new Vector3(1.25f, -0.5f, 0f);

        readonly GameObject[] _spots = new GameObject[Spots], _chunks = new GameObject[3];
        readonly Vector3[] _spotAt = new Vector3[Spots], _chunkHome = new Vector3[3];
        GameObject _liquid; WeldTrack _wipe; int _removed, _drag = -1; float _drain; bool _done; Vector3 _grab;

        public string ManualNote => "Xả hết dung dịch cũ trước, lau sạch thành bình rồi gắp toàn bộ cặn ra khay.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            var parts = b.Machine.PuzzleState(Id).Split(',');
            int mask = 0;
            if (parts.Length == 2) { int.TryParse(parts[0], out mask); int.TryParse(parts[1], out _removed); }
            _drain = b.Machine.CurrentStep(Id) >= 1 ? DrainSeconds : 0f;
            if (_done) { mask = (1 << Spots) - 1; _removed = 7; _drain = DrainSeconds; }
            _wipe = new WeldTrack(Spots, mask);

            F.Box(root, "TankRim", new Vector3(0f, -0.02f, 0.075f), 1.6f, 1.05f, A.Brass, 0.08f);
            F.Box(root, "Tank", new Vector3(0f, -0.02f, 0.06f), 1.5f, 0.95f, A.SkyPale, 0.05f);
            _liquid = F.Unit(root, "Liquid", false, A.Burnt);
            UpdateLiquid();
            Cooling.Button(b, root, "DrainValve", new Vector3(-1.15f, -0.45f, 0f), new Vector2(0.42f, 0.18f), "VAN XẢ", "drain", 0, b.MatLatch);
            b.Deco(root, "Tray", Tray + new Vector3(0f, 0f, 0.05f), new Vector3(0.45f, 0.28f, 0.04f), b.MatTarget);
            b.Label(root, "KHAY CẶN", Tray + new Vector3(0f, -0.22f, -0.05f), 0.015f);
            for (int i = 0; i < Spots; i++)
            {
                _spotAt[i] = new Vector3(-0.52f + (i % 4) * 0.35f, 0.3f - (i / 4) * 0.19f, -0.02f);
                _spots[i] = b.Deco(root, "Spot_" + i, _spotAt[i], new Vector3(0.14f, 0.1f, 0.02f), b.MatLatch);
                _spots[i].SetActive(_drain >= DrainSeconds && !_wipe.IsWelded(i));
            }
            for (int i = 0; i < 3; i++)
            {
                _chunkHome[i] = new Vector3(-0.4f + i * 0.4f, -0.42f, -0.06f);
                _chunks[i] = Wires.Handle(b, root, "Chunk_" + i, _chunkHome[i], "chunk", i, 0.13f);
                var body = b.Deco(_chunks[i].transform, "Body", Vector3.zero, new Vector3(0.15f, 0.12f, 0.1f), b.MatPart);
                body.transform.localRotation = Quaternion.Euler(0f, 0f, 25f * i + 15f);
                _chunks[i].SetActive(_drain >= DrainSeconds && (_removed & (1 << i)) == 0);
            }
            if (!_done) b.Say(_drain < DrainSeconds ? "Giữ chuột trên van xả để rút dung dịch cũ." : "Lau sạch thành bình và kéo cặn vào khay, xong thì Enter.");
        }

        void UpdateLiquid()
        {
            float h = 0.85f * (1f - Mathf.Clamp01(_drain / DrainSeconds));
            _liquid.SetActive(h > 0.01f);
            _liquid.transform.localScale = new Vector3(1.4f, h, 1f);
            _liquid.transform.localPosition = new Vector3(0f, -0.45f + h * 0.5f, 0.02f);
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _drain >= DrainSeconds ? 1 : 0, _wipe.Mask.ToString(CultureInfo.InvariantCulture) + "," + _removed);

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (_drain < DrainSeconds)
            {
                if (!inp.PrimaryHeld || !(b.Pick() is RepairPart v) || v.kind != "drain") return;
                _drain += Time.deltaTime; UpdateLiquid();
                if (_drain < DrainSeconds) return;
                foreach (var s in _spots) s.SetActive(true);
                foreach (var c in _chunks) c.SetActive(true);
                Save(b); b.Say("Đã xả hết. Lau sạch thành bình và kéo cặn vào khay.");
                return;
            }
            if (inp.PrimaryPressed && b.Pick() is RepairPart p && p.kind == "chunk" && b.PointerOnPlane(out var g))
            { _drag = p.index; _grab = _chunks[_drag].transform.position - g; }
            if (!b.PointerOnPlane(out var w)) return;
            if (_drag >= 0)
            {
                var t = _chunks[_drag].transform;
                if (inp.PrimaryHeld) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
                if (!inp.PrimaryReleased) return;
                if (Vector2.Distance(t.localPosition, Tray) < 0.3f) { _removed |= 1 << _drag; t.gameObject.SetActive(false); Save(b); }
                else t.localPosition = _chunkHome[_drag];
                _drag = -1;
                return;
            }
            if (!inp.PrimaryHeld) return;
            var local = _liquid.transform.parent.InverseTransformPoint(w);
            for (int i = 0; i < Spots; i++)
                if (!_wipe.IsWelded(i) && Vector2.Distance(local, _spotAt[i]) < 0.12f && _wipe.Weld(i)) { _spots[i].SetActive(false); Save(b); }
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (_drain < DrainSeconds || !_wipe.Full || _removed != 7)
            {
                b.Fail(_drain < DrainSeconds ? "Bình chưa xả hết." : "Chưa sạch: đã lau " + Mathf.RoundToInt(_wipe.CoveragePercent) + " %, cặn còn " + (3 - Count(_removed)) + ".");
                return;
            }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Bình đã sạch."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }

        static int Count(int mask) => (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1);
    }

    /// <summary>R14: tháo 4 bu lông khớp → gỡ gioăng cũ → xoay gioăng mới đúng chiều, đặt đúng tâm → siết lại → Enter.</summary>
    public sealed class R14Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R14";
        static readonly Vector3 Seat = new Vector3(0f, -0.05f, 0f), Home = new Vector3(1.15f, -0.45f, -0.08f);

        readonly GameObject[] _bolts = new GameObject[4];
        GameObject _old, _gasket, _rotate; Transform _ring;
        int _stage, _boltMask, _turns; bool _placed, _done, _drag; Vector3 _grab;

        public string ManualNote => "Đặt gioăng đúng chiều (vấu gioăng trùng vạch trên mặt khớp) và đúng tâm: lệch ≤5 cm, gioăng kỹ ≤10 cm.";

        static float Tolerance(RepairBay b) => b.Inv.Available(new ItemId("CRA04"), CraftQuality.Fine) > 0 ? PlateRules.FineToleranceCm : PlateRules.StandardToleranceCm;

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            _turns = 1 + Mathf.Abs(b.Seed % 3);   // gioăng ban đầu lệch chiều 90–270°
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == 3) { int.TryParse(parts[0], out _boltMask); int.TryParse(parts[1], out _turns); _placed = parts[2] == "1"; }
            _stage = b.Machine.CurrentStep(Id);   // 0 tháo bu lông, 1 gỡ gioăng cũ, 2 đặt gioăng, 3 siết lại
            if (_done) { _stage = 3; _boltMask = 15; _turns = 0; _placed = true; }

            F.Box(root, "Flange", Seat + new Vector3(0f, 0f, 0.07f), 0.98f, 0.98f, A.Sage, 0.1f);
            F.Ring(root, "Pipe", Seat + new Vector3(0f, 0f, 0.055f), 0.15f, 0.30f, A.Brass);
            F.Disc(root, "Bore", Seat + new Vector3(0f, 0f, 0.05f), 0.145f, A.InkSoft, false);
            b.Deco(root, "SeatMark", Seat + new Vector3(0f, 0.39f, 0.03f), new Vector3(0.05f, 0.14f, 0.03f), b.MatDone);
            for (int i = 0; i < 4; i++)
            {
                var pos = Seat + new Vector3(i % 2 == 0 ? -0.38f : 0.38f, i < 2 ? 0.38f : -0.38f, -0.06f);
                _bolts[i] = Wires.Handle(b, root, "Bolt_" + i, pos, "bolt", i, 0.12f);
                F.Bolt(_bolts[i].transform, "Head", Vector3.zero, 0.07f, A.Wood);
            }
            _old = Wires.Handle(b, root, "OldGasket", Seat + new Vector3(0f, 0f, -0.02f), "old", 0, 0.25f);
            Ring(b, _old.transform, b.MatPart);
            _old.SetActive(_stage == 1);
            _gasket = Wires.Handle(b, root, "Gasket", _placed ? Seat + new Vector3(0f, 0f, -0.04f) : Home, "gasket", 0, 0.25f);
            _ring = Ring(b, _gasket.transform, b.MatDone);
            _ring.localRotation = Quaternion.Euler(0f, 0f, -90f * _turns);
            _gasket.SetActive(_stage >= 2);
            _rotate = Cooling.Button(b, root, "Rotate", new Vector3(-1.15f, -0.45f, 0f), new Vector2(0.42f, 0.18f), "XOAY 90°", "rotate", 0, b.MatLatch);
            _rotate.SetActive(_stage == 2 && !_done);
            ShowBolts();
            if (!_done) b.Say(Hint());
        }

        /// <summary>Vòng gioăng, có vấu chỉ chiều ở phía trên.</summary>
        static Transform Ring(RepairBay b, Transform parent, Material mat)
        {
            var ring = new GameObject("Ring").transform;
            ring.SetParent(parent, false);
            F.Ring(ring, "Seal", Vector3.zero, 0.19f, 0.25f, mat == b.MatDone ? A.Ok : A.Burnt);
            b.Deco(ring, "Notch", new Vector3(0f, 0.29f, 0f), new Vector3(0.07f, 0.09f, 0.04f), mat);
            return ring;
        }

        string Hint() => _stage == 0 ? "Bấm 4 bu lông để tháo khớp." : _stage == 1 ? "Bấm vào gioăng cũ để gỡ."
            : _stage == 2 ? "Xoay gioăng đúng chiều rồi kéo vào giữa mặt khớp." : "Siết lại 4 bu lông, rồi Enter.";

        /// <summary>Stage 0: bu lông còn = chưa tháo; stage 3: bu lông hiện = đã siết.</summary>
        void ShowBolts()
        {
            for (int i = 0; i < 4; i++)
            {
                bool bit = (_boltMask & (1 << i)) != 0;
                bool visible = _stage == 0 ? !bit : _stage == 3;
                _bolts[i].SetActive(visible || _stage == 3);
                _bolts[i].transform.GetChild(0).gameObject.SetActive(_stage == 0 ? !bit : bit);
            }
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _stage, _boltMask + "," + _turns + "," + (_placed ? 1 : 0));

        void Advance(RepairBay b, int stage) { _stage = stage; _boltMask = 0; ShowBolts(); Save(b); b.Say(Hint()); }

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            var hit = inp.PrimaryPressed ? b.Pick() : null;
            if (_stage == 0 || _stage == 3)
            {
                if (hit == null || hit.kind != "bolt") return;
                _boltMask |= 1 << hit.index; ShowBolts(); Save(b);
                if (_boltMask != 15) return;
                if (_stage == 0) { _old.SetActive(true); Advance(b, 1); }
                else b.Say("Đã siết đủ. Enter để kiểm tra.");
            }
            else if (_stage == 1)
            {
                if (hit == null || hit.kind != "old") return;
                _old.SetActive(false); _gasket.SetActive(true); _rotate.SetActive(true); Advance(b, 2);
            }
            else
            {
                if (hit != null && hit.kind == "rotate") { _turns = (_turns + 1) % 4; _ring.localRotation = Quaternion.Euler(0f, 0f, -90f * _turns); Save(b); return; }
                if (hit != null && hit.kind == "gasket" && b.PointerOnPlane(out var g)) { _drag = true; _grab = _gasket.transform.position - g; }
                if (!_drag) return;
                var t = _gasket.transform;
                if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
                if (!inp.PrimaryReleased) return;
                _drag = false;
                var d = t.localPosition - Seat;
                float tol = Tolerance(b);
                if (PlateRules.Within(d.x, d.y, tol))
                {
                    if (_turns != 0) { b.Fail("Sai chiều — vấu gioăng chưa trùng vạch."); t.localPosition = Home; return; }
                    t.localPosition = Seat + new Vector3(0f, 0f, -0.04f); _placed = true; _rotate.SetActive(false); Advance(b, 3);
                }
                else if (new Vector2(d.x, d.y).magnitude < 0.3f) b.Fail("Lệch " + PlateRules.ErrorCm(d.x, d.y).ToString("0") + " cm (cần ≤" + tol.ToString("0") + " cm) — kéo chỉnh tiếp.");
                else t.localPosition = Home;
            }
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (_stage != 3 || _boltMask != 15) { b.Fail("Chưa xong: " + Hint()); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Khớp kín, không rò rỉ."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }

    /// <summary>R15: kéo bơm hỏng ra khay → chọn bơm tương thích (lưu lượng 60–80, đầu nối K) kéo vào đế → Enter.</summary>
    public sealed class R15Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R15";
        static readonly Vector3 Mount = new Vector3(0f, 0.1f, -0.06f), Tray = new Vector3(1.2f, 0.2f, 0f);

        sealed class Pump { public int flow; public char port; public string variant = ""; public GameObject go; public Vector3 home; }
        List<Pump> _pumps;
        GameObject _old; int _in = -1, _drag = -2; bool _removed, _done; Vector3 _grab;

        public string ManualNote => "Bơm tương thích: lưu lượng 60–80, đầu nối K. Loại B (nếu có): dải lưu lượng ở bước nạp rộng hơn nhưng phản hồi chậm hơn.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            if (int.TryParse(b.Machine.PuzzleState(Id), out var saved)) _in = saved;
            _removed = _done || b.Machine.CurrentStep(Id) >= 1;
            bool usedB = b.World.IsSet(new FlagId(CoolingRules.Com02BFlag));

            F.Box(root, "Mount", Mount + new Vector3(0f, 0f, 0.09f), 0.66f, 0.36f, A.Recess);
            b.Label(root, "ĐẾ BƠM · ĐẦU NỐI K", Mount + new Vector3(0f, 0.32f, -0.05f), 0.016f);

            var basic = new[] { new Pump { flow = 70, port = 'K' }, new Pump { flow = 90, port = 'K' }, new Pump { flow = 70, port = 'L' } };
            int rot = Mathf.Abs(b.Seed % 3);
            _pumps = new List<Pump> { basic[rot], basic[(rot + 1) % 3], basic[(rot + 2) % 3] };
            if (b.Inv.Available(new ItemId("COM02"), CoolingRules.PumpVariantB) > 0 || (_done && usedB))
                _pumps.Add(new Pump { flow = 70, port = 'K', variant = CoolingRules.PumpVariantB });

            for (int i = 0; i < _pumps.Count; i++)
            {
                var p = _pumps[i];
                p.home = new Vector3((i - (_pumps.Count - 1) * 0.5f) * 0.68f, -0.4f, -0.06f);
                p.go = Wires.Handle(b, root, "Pump_" + i, p.home, "pump", i, 0.18f);
                F.Pump(p.go.transform, false);
                b.Label(p.go.transform, "Lưu " + p.flow + " · " + p.port + (p.variant == "" ? "" : " · loại " + p.variant), new Vector3(0f, -0.24f, -0.1f), 0.014f);
            }
            if (_done) _in = _pumps.FindIndex(p => CoolingRules.PumpCompatible(p.flow, p.port) && p.variant == (usedB ? CoolingRules.PumpVariantB : ""));
            if (_in >= _pumps.Count) _in = -1;
            if (_in >= 0) _pumps[_in].go.transform.localPosition = Mount;
            if (!_removed)
            {
                _old = Wires.Handle(b, root, "OldPump", Mount, "old", 0, 0.2f);
                F.Pump(_old.transform, true);
                b.Label(_old.transform, "hỏng", new Vector3(0f, -0.24f, -0.1f), 0.015f);
                b.Deco(root, "Tray", Tray + new Vector3(0f, 0f, 0.05f), new Vector3(0.45f, 0.3f, 0.04f), b.MatTarget);
                b.Label(root, "KHAY BỎ", Tray + new Vector3(0f, -0.23f, -0.05f), 0.015f);
            }
            if (!_done) b.Say(_removed ? "Chọn bơm tương thích, kéo vào đế, rồi Enter." : "Kéo bơm hỏng sang khay bỏ.");
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, _removed ? 1 : 0, _in.ToString(CultureInfo.InvariantCulture));

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            var inp = b.Input;
            if (inp.PrimaryPressed && b.Pick() is RepairPart part && b.PointerOnPlane(out var g))
            {
                if (part.kind == "old") { _drag = -1; _grab = _old.transform.position - g; }
                else if (part.kind == "pump")
                {
                    if (!_removed) { b.Fail("Tháo bơm hỏng trước."); return; }
                    _drag = part.index; _grab = _pumps[_drag].go.transform.position - g;
                    if (_in == _drag) _in = -1;
                }
            }
            if (_drag == -2) return;
            var t = _drag == -1 ? _old.transform : _pumps[_drag].go.transform;
            if (inp.PrimaryHeld && b.PointerOnPlane(out var w)) t.position = new Vector3(w.x + _grab.x, w.y + _grab.y, t.position.z);
            if (!inp.PrimaryReleased) return;
            if (_drag == -1)
            {
                if (Vector2.Distance(t.localPosition, Tray) < 0.3f) { _removed = true; t.gameObject.SetActive(false); Save(b); b.Say("Đã tháo bơm hỏng. Chọn bơm tương thích."); }
                else t.localPosition = Mount;
            }
            else
            {
                var p = _pumps[_drag];
                if (Vector2.Distance(t.localPosition, Mount) >= 0.25f) t.localPosition = p.home;
                else if (p.port != 'K') { t.localPosition = p.home; b.Fail("Đầu nối " + p.port + " không đặt được vào đế K."); }
                else
                {
                    if (_in >= 0) _pumps[_in].go.transform.localPosition = _pumps[_in].home;
                    _in = _drag; t.localPosition = Mount;
                }
                Save(b);
            }
            _drag = -2;
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!_removed || _in < 0) { b.Fail("Chưa có bơm trên đế."); return; }
            var p = _pumps[_in];
            if (!CoolingRules.PumpCompatible(p.flow, p.port)) { b.Fail("Không tương thích — sai lưu lượng (không mất gì)."); return; }
            var flag = new FlagId(CoolingRules.Com02BFlag);
            if (p.variant == CoolingRules.PumpVariantB) b.World.Set(flag); else b.World.Clear(flag);
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss, p.variant)) { _done = true; b.Say("Bơm quay đều."); b.OnTaskCompleted(Id); }
            else { b.World.Clear(flag); b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss)); }
        }
    }

    /// <summary>R16 (LV3): chỉnh van nạp/xả 0–3, chờ phản hồi trễ, mức và lưu lượng trong dải thì Enter.</summary>
    public sealed class R16Puzzle : IBayPuzzle, IHasManualNote
    {
        const string Id = "R16";
        static readonly string[] Names = { "VAN NẠP", "VAN XẢ" };

        readonly int[] _valve = new int[2];
        readonly TextMesh[] _valveText = new TextMesh[2];
        readonly Transform[] _wheel = new Transform[2];
        TextMesh _read; Transform _bar; float _elapsed; bool _pumpB, _done, _shownSettled;
        int _level = 50, _flow;

        public string ManualNote => "Đạt khi mức " + CoolingRules.MinLevel + "–" + CoolingRules.MaxLevel + " % và lưu lượng " + CoolingRules.MinFlow(_pumpB) + "–" + CoolingRules.MaxFlow(_pumpB)
            + ". Van nạp nhiều hơn thì mức tăng; mở càng nhiều thì lưu lượng càng lớn. Chỉ số phản hồi sau " + CoolingRules.ResponseSeconds(_pumpB).ToString("0") + " giây.";

        public void Build(RepairBay b, Transform root)
        {
            _done = b.Machine.IsCompleted(Id);
            _pumpB = b.World.IsSet(new FlagId(CoolingRules.Com02BFlag));
            var parts = b.Machine.PuzzleState(Id).Split(',');
            if (parts.Length == 5)
            {
                int.TryParse(parts[0], out _valve[0]); int.TryParse(parts[1], out _valve[1]);
                float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out _elapsed);
                int.TryParse(parts[3], out _level); int.TryParse(parts[4], out _flow);
            }
            if (_done) { _valve[0] = 2; _valve[1] = 1; _level = CoolingRules.Level(2, 1); _flow = CoolingRules.Flow(2, 1); _elapsed = CoolingRules.ResponseSeconds(_pumpB); }

            F.Box(root, "Pipe", new Vector3(0f, 0.05f, 0.085f), 1.9f, 0.09f, A.Brass);
            F.Box(root, "TankRim", new Vector3(0f, -0.05f, 0.078f), 0.53f, 1.08f, A.Brass, 0.08f);
            F.Box(root, "TankBack", new Vector3(0f, -0.05f, 0.07f), 0.45f, 1f, A.SkyPale, 0.05f);
            _bar = F.Unit(root, "Level", false, A.Sky).transform;
            for (int i = 1; i < 10; i++)   // vạch chia 10 %
                F.Stroke(root, "Tick", new Vector3(0.19f, -0.525f + 0.095f * i, 0.01f), new Vector3(i == 5 ? 0.09f : 0.13f, -0.525f + 0.095f * i, 0.01f), 0.01f, A.InkSoft);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.95f : 0.95f;
                var valve = Wires.Handle(b, root, "Valve_" + i, new Vector3(x, 0.05f, 0f), "valve", i, 0.2f);
                _wheel[i] = F.Valve(valve.transform, Vector3.zero, 0.19f);
                b.Label(root, Names[i], new Vector3(x, 0.31f, -0.05f), 0.02f);
                _valveText[i] = b.Label(root, "", new Vector3(x, -0.22f, -0.05f), 0.022f);
            }
            _read = b.Label(root, "", new Vector3(0f, -0.66f, -0.1f), 0.018f);
            Refresh();
            if (!_done) b.Say("Bấm van để đổi độ mở (0–3), chờ chỉ số phản hồi rồi Enter.");
        }

        bool Settled => _elapsed >= CoolingRules.ResponseSeconds(_pumpB);

        void Refresh()
        {
            _shownSettled = Settled;
            for (int i = 0; i < 2; i++) { _valveText[i].text = "mở " + _valve[i]; _wheel[i].localRotation = Quaternion.Euler(0f, 0f, -72f * _valve[i]); }
            _read.text = "Mức " + _level + " %   ·   Lưu lượng " + _flow + (Settled ? "" : "   (đang phản hồi…)");
            float h = 0.95f * Mathf.Clamp01(_level / 100f);
            _bar.localScale = new Vector3(0.38f, Mathf.Max(0.01f, h), 1f);
            _bar.localPosition = new Vector3(0f, -0.525f + h * 0.5f, 0.02f);
        }

        void Save(RepairBay b) => b.Machine.SetProgress(Id, 1,
            _valve[0] + "," + _valve[1] + "," + _elapsed.ToString("R", CultureInfo.InvariantCulture) + "," + _level + "," + _flow);

        public void Tick(RepairBay b)
        {
            if (_done || b.Input == null) return;
            if (b.Input.PrimaryPressed && b.Pick() is RepairPart p && p.kind == "valve")
            {
                _valve[p.index] = (_valve[p.index] + 1) % (CoolingRules.MaxValve + 1);
                _elapsed = 0f; Refresh(); Save(b);
                return;
            }
            if (Settled || (_valve[0] == 0 && _valve[1] == 0 && _level == 50 && _flow == 0)) return;
            _elapsed += Time.deltaTime;   // Tick không chạy khi mở manual nên thời gian phản hồi cũng dừng
            if (Settled) { _level = CoolingRules.Level(_valve[0], _valve[1]); _flow = CoolingRules.Flow(_valve[0], _valve[1]); Refresh(); }
            Save(b);
        }

        public void Confirm(RepairBay b)
        {
            if (_done) return;
            if (!Settled) { b.Fail("Chờ chỉ số phản hồi đã."); return; }
            if (!CoolingRules.InRange(_level, _flow, _pumpB)) { b.Fail("Mức hoặc lưu lượng chưa đạt — chỉnh van rồi thử lại (không mất gì)."); return; }
            if (b.Machine.TryComplete(Id, b.Inv, b.Know, out var miss)) { _done = true; b.Say("Không rò rỉ, hệ làm mát tuần hoàn."); b.OnTaskCompleted(Id); }
            else b.Fail("Đạt, nhưng chưa thể xác nhận: " + string.Join("; ", miss));
        }
    }
}
