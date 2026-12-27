using System.Globalization;
using SevenDays.Core;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;

namespace SevenDays.Presentation.Repair
{
    /// <summary>
    /// Vị trí linh kiện trên ba bảng sửa (hình M01, M02, M05 ở chương 4 GDD), tính bằng pixel hình. Bảng và các puzzle cùng đọc từ đây.
    /// </summary>
    public static class PanelLayout
    {
        // M01 · cụm bánh răng: 1 vòng quay, 2 bánh răng lớn, 3 trục bánh răng nhỏ, 4 tấm kết cấu, 5 đường nứt, 6 ổ trục, 7 cần chiều quay, 8 nút THỬ
        public static readonly Vector2 RingM01 = new Vector2(350f, 305f);
        public const float RingM01In = 222f, RingM01Out = 242f, BearingR = 232f;
        public static readonly Vector2 BigGear = new Vector2(295f, 297f), SmallGear = new Vector2(448f, 330f);
        public const float BigRoot = 82f, BigTip = 100f, SmallRoot = 44f, SmallTip = 55f;
        public const int BigTeeth = 14, SmallTeeth = 10;
        public static readonly Vector2 SmallGearHome = new Vector2(600f, 560f);
        public static Vector2 Bearing(int i) { float a = (90f + i * 120f) * Mathf.Deg2Rad; return RingM01 + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * BearingR; }
        public static readonly Vector2 Plate = new Vector2(803.5f, 221.5f);
        public const float PlateW = 263f, PlateH = 217f;
        public static Vector2 Bolt(int i) => Plate + new Vector2(i % 2 == 0 ? -98f : 98f, i < 2 ? -78f : 78f);
        public static readonly Vector2 LeverBox = new Vector2(744f, 473f), TestButton = new Vector2(890f, 475f), TestAside = new Vector2(1002f, 221.5f), WatchSpot = new Vector2(1000f, 572f);

        // M02 · lõi năng lượng: 1 vỏ lõi, 2 chốt I–III, 3 tinh thể, 4 máy đo, 5 khe đồng hồ, 6 núm P/K, 7 đồng hồ nhiệt H / ổn định S
        public static readonly Vector2 RingM02 = new Vector2(350f, 318f);
        public const float RingM02In = 168f, RingM02Out = 228f;
        public static readonly Vector2[] Latch = { new Vector2(350f, 122f), new Vector2(180f, 412f), new Vector2(520f, 412f) };
        public static readonly Vector2 Crystal = new Vector2(350f, 296f), Meter = new Vector2(350f, 452f), CoreTray = new Vector2(615f, 562f);
        public static readonly Vector2 WatchSlot = new Vector2(743f, 86f), GaugeH = new Vector2(717f, 248f), GaugeS = new Vector2(889f, 248f);
        public static readonly Vector2 KnobP = new Vector2(717f, 470f), KnobK = new Vector2(889f, 470f), TestM02 = new Vector2(985f, 92f);

        // M05 · bảng điều khiển: 1 công tắc A–F, 2 màn hình, 3 đế chip, 4 núm, 5 nút ký hiệu, 6 cần nguồn
        public static readonly Vector2 ScreenPos = new Vector2(318f, 172f), ChipSocket = new Vector2(706f, 167f), Knob = new Vector2(912f, 172f);
        public static Vector2 Switch(int i) => new Vector2(135f + 82f * i, 436f);
        public static Vector2 Lamp(int i) => new Vector2(135f + 82f * i, 340f);
        public static Vector2 SymbolButton(int slot) => new Vector2(662f + 86f * slot, 425f);
        public static readonly Vector2 Slider = new Vector2(955f, 420f);
        public static readonly Vector2 TestM05 = new Vector2(955f, 560f), RotateButton = new Vector2(995f, 288f);
        public static Vector2 SpareChip(int i) => new Vector2(652f + 78f * i, 318f);
        public static Vector2 SpareSwitch(int i) => new Vector2(700f + 90f * i, 548f);

        public static Vector3 P(Vector2 px, float z = 0f) => A.At(px.x, px.y, z);
    }

    /// <summary>
    /// Vẽ phần cố định của bảng mô-đun và trạng thái các việc không được chọn; việc đang chọn do puzzle của nó tự vẽ.
    /// Vùng của việc đang chọn được tô nền vàng nhạt để người chơi biết nhìn vào đâu.
    /// </summary>
    public static class ModuleBoard
    {
        public static bool Supports(string module) => Drawn(module) || Bench(module);
        /// <summary>Bảng có hình thiết kế riêng: phần cố định vẽ ở đây.</summary>
        static bool Drawn(string module) => module == "M01" || module == "M02" || module == "M05";
        /// <summary>Khoang đã sửa sẵn: bảng trống, mọi linh kiện do việc đang chọn vẽ (<see cref="FlatPart"/>).</summary>
        public static bool Bench(string module) => module == "M03" || module == "M04" || module == "M06";
        /// <summary>Tranh nền phía sau; ba khoang sửa sẵn chưa có tranh riêng nên dùng tranh gần nhất.</summary>
        public static string BackdropOf(string module) => module == "M03" ? "M05" : module == "M04" ? "M02" : module == "M06" ? "M01" : module;

        public static void Draw(RepairBay b, Transform root, string module, string active, string focus = null)
        {
            A.Rect(root, "Frame", A.At(A.CenterX, A.CenterY, 0.08f), A.BoardW + 36f, A.BoardH + 36f, A.Brass, 40f, 5f);
            A.Rect(root, "FrameInner", A.At(A.CenterX, A.CenterY, 0.07f), A.BoardW + 8f, A.BoardH + 8f, A.BrassDark, 31f, 0f);
            A.Rect(root, "Board", A.At(A.CenterX, A.CenterY, 0.06f), A.BoardW, A.BoardH, A.Board, 28f, 4f);
            for (int i = 0; i < 4; i++)   // đinh tán bốn góc
                A.Hex6(root, "Rivet_" + i, A.At(A.CenterX + (i % 2 == 0 ? -1f : 1f) * (A.BoardW * 0.5f - 24f), A.CenterY + (i < 2 ? -1f : 1f) * (A.BoardH * 0.5f - 24f), 0.045f), 10f, A.Brass, 2f);
            FocusFor(root, focus ?? active);
            if (module == "M01") M01(b, root, active);
            else if (module == "M02") M02(b, root, active);
            else if (module == "M05") M05(b, root, active);
        }

        static void FocusFor(Transform root, string active)
        {
            switch (active)
            {
                case "R01": case "R02": A.Focus(root, 850f, 340f, 408f, 530f); break;
                case "R03": A.Focus(root, 500f, 430f, 260f, 330f); break;
                case "R04": A.Focus(root, 350f, 305f, 530f, 0f, true); A.Focus(root, 744f, 452f, 190f, 160f); break;
                case "R05": A.Focus(root, 350f, 318f, 500f, 0f, true); A.Focus(root, 615f, 562f, 130f, 100f); break;
                case "R06": A.Focus(root, 350f, 318f, 360f, 0f, true); break;
                case "R07": A.Focus(root, 350f, 318f, 500f, 0f, true); A.Focus(root, 615f, 562f, 130f, 110f); break;
                case "R08": A.Focus(root, 828f, 330f, 430f, 580f); break;
                case "R17": A.Focus(root, 340f, 430f, 520f, 240f); A.Focus(root, 745f, 548f, 230f, 150f); break;
                case "R18": A.Focus(root, 833f, 232f, 460f, 306f); break;
                case "R19": A.Focus(root, 330f, 360f, 540f, 340f); break;
                case "R20": A.Focus(root, 912f, 165f, 180f, 0f, true); A.Focus(root, 790f, 450f, 380f, 140f); A.Focus(root, 318f, 172f, 480f, 230f); break;
            }
        }

        static bool Done(RepairBay b, string id) => b.Machine != null && b.Machine.IsCompleted(id);

        static void Caption(Transform root, string text, float x, float y) => A.Text(root, text, A.At(x, y, 0.02f), 16f, A.InkSoft);

        // ---------------- M01 ----------------
        static void M01(RepairBay b, Transform root, string active)
        {
            var c = PanelLayout.RingM01;
            A.Ring(root, "Ring", PanelLayout.P(c, 0.03f), PanelLayout.RingM01In, PanelLayout.RingM01Out, A.Brass);
            A.Ring(root, "RingInner", PanelLayout.P(c, 0.025f), PanelLayout.RingM01In - 6f, PanelLayout.RingM01In - 4f, A.Ink, 0f);
            for (int i = 0; i < 3; i++) A.Circle(root, "Bearing_" + i, PanelLayout.P(PanelLayout.Bearing(i), 0.02f), 20f, A.Sky);

            if (active != "R04")
            {
                A.Gear(root, "BigGear", PanelLayout.P(PanelLayout.BigGear, 0.02f), PanelLayout.BigRoot, PanelLayout.BigTip, PanelLayout.BigTeeth, A.Clay, 22f);
                if (active != "R03") SmallGearState(b, root);
            }

            // khung tấm kết cấu (4), đường nứt (5), tấm và bốn ốc
            var plate = PanelLayout.Plate;
            A.Rect(root, "PlateFrame", PanelLayout.P(plate, 0.04f), PanelLayout.PlateW, PanelLayout.PlateH, A.Recess, 4f);
            Caption(root, "TẤM KẾT CẤU", plate.x, 96f);
            if (active != "R02")
            {
                // Tấm đế cũ: nứt, rồi hàn lại; tấm kết cấu mới (R01) đặt chồng lên nó.
                bool welded = Done(b, "R02");
                A.Rect(root, "BasePlate", PanelLayout.P(plate, 0.035f), PanelLayout.PlateW - 8f, PanelLayout.PlateH - 8f, BasePlate, 4f, 2f);
                A.Polyline(root, welded ? "Weld" : "Crack", CrackPoints(), 0.03f, welded ? 6f : 4f, welded ? A.Ok : A.Ink);
            }
            if (active != "R01" && Done(b, "R01")) PlateWithBolts(root, PanelLayout.P(plate, 0.01f), true);

            // cần chiều quay (7) và nút THỬ (8). Khi làm tấm kết cấu thì chỗ này để tấm chờ lắp, nút THỬ dời sang cạnh khung.
            bool plateWork = active == "R01" || active == "R02";
            if (!plateWork)
            {
                A.Rect(root, "LeverBox", PanelLayout.P(PanelLayout.LeverBox, 0.03f), 142f, 97f, A.Paper, 12f);
                Caption(root, "CHIỀU QUAY", PanelLayout.LeverBox.x, 410f);
                if (active != "R04") DirectionLever(root, !Done(b, "R04") || LubeRules.Clockwise(b.Seed));
            }
            TestButton(b, root, plateWork ? PanelLayout.TestAside : PanelLayout.TestButton, 45f);
        }

        /// <summary>Màu tấm đế cũ dưới khung, khác hẳn tấm kết cấu mới.</summary>
        public static readonly Color BasePlate = A.Hex(0xCDB28A);

        /// <summary>Nút THỬ: bấm như phím Enter.</summary>
        static void TestButton(RepairBay b, Transform root, Vector2 at, float radius)
        {
            var test = Wires.Handle(b, root, "TestButton", PanelLayout.P(at, 0.01f), "test", 0, A.U(radius + 1f));
            A.Circle(test.transform, "Face", Vector3.zero, radius, A.Accent);
            A.Text(test.transform, "THỬ", new Vector3(0f, 0f, -0.01f), radius * 0.49f, A.Paper);
        }

        /// <summary>Việc đang mở có bước xác nhận bằng nút THỬ không (tháo lõi cũ thì kéo ra khay là xong).</summary>
        static bool NeedsTest(RepairBay b, string active) => active.Length > 0 && active != "R05" && !Done(b, active);

        static void SmallGearState(RepairBay b, Transform root)
        {
            if (Done(b, "R03"))
            {
                A.Gear(root, "SmallGear", PanelLayout.P(PanelLayout.SmallGear, 0.02f), PanelLayout.SmallRoot, PanelLayout.SmallTip, PanelLayout.SmallTeeth, A.Wood, 10f);
                return;
            }
            A.Ring(root, "AxleGhost", PanelLayout.P(PanelLayout.SmallGear, 0.02f), PanelLayout.SmallTip - 3f, PanelLayout.SmallTip, A.InkSoft, 0f);
            A.Circle(root, "Axle", PanelLayout.P(PanelLayout.SmallGear, 0.02f), 10f, A.InkSoft);
        }

        /// <summary>Đường nứt dọc giữa tấm (pixel hình).</summary>
        public static Vector2[] CrackPoints()
        {
            var p = new Vector2[11];
            for (int i = 0; i < p.Length; i++)
                p[i] = new Vector2(PanelLayout.Plate.x + (i % 2 == 0 ? -7f : 7f) + (i == 4 ? 10f : 0f), PanelLayout.Plate.y - 96f + i * 19.2f);
            return p;
        }

        /// <summary>Tấm kết cấu như hình M01: nền xanh xám, bốn ốc lục giác ở góc.</summary>
        public static GameObject PlateWithBolts(Transform parent, Vector3 pos, bool bolts)
        {
            var go = A.Rect(parent, "Plate", pos, PanelLayout.PlateW, PanelLayout.PlateH, A.Sage, 4f);
            if (!bolts) return go;
            for (int i = 0; i < 4; i++)
            {
                var d = PanelLayout.Bolt(i) - PanelLayout.Plate;
                A.Hex6(go.transform, "Bolt_" + i, new Vector3(A.U(d.x), -A.U(d.y), -0.006f), 14f, A.Wood);
            }
            return go;
        }

        /// <summary>Cần gạt chiều quay trong hộp (7): thuận = nghiêng phải, ngược = nghiêng trái như hình.</summary>
        public static Transform DirectionLever(Transform parent, bool clockwise)
        {
            var pivot = new GameObject("Lever").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = A.At(744f, 505f, 0.01f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, clockwise ? -38f : 38f);
            A.Segment(pivot, "Stick", Vector3.zero, new Vector3(0f, A.U(62f), 0f), 9f, A.Ink);
            A.Circle(pivot, "Ball", new Vector3(0f, A.U(62f), -0.004f), 13f, A.Accent);
            A.Circle(pivot, "Hinge", new Vector3(0f, 0f, -0.004f), 7f, A.InkSoft, 0f);
            return pivot;
        }

        // ---------------- M02 ----------------
        static void M02(RepairBay b, Transform root, string active)
        {
            var c = PanelLayout.RingM02;
            A.Ring(root, "Shell", PanelLayout.P(c, 0.03f), PanelLayout.RingM02In, PanelLayout.RingM02Out, A.Brass);
            A.Circle(root, "Chamber", PanelLayout.P(c, 0.035f), PanelLayout.RingM02In, A.SkyPale, 0f, 64);

            bool r05 = Done(b, "R05"), r07 = Done(b, "R07");
            if (active != "R05" && active != "R07")
                for (int i = 0; i < 3; i++) Latch(root, i, r05 && !r07);
            if (active != "R05" && active != "R06" && active != "R07")
            {
                var at = PanelLayout.P(PanelLayout.Crystal, 0.02f);
                if (r07) A.Crystal(root, "Core", at, 1f, A.Sky, false);
                else if (!r05) A.Crystal(root, "OldCore", at, 1f, A.Off, true);
                else A.Dashed(root, "EmptySocket", at, 140f, 220f, A.InkSoft);
            }

            A.Rect(root, "Meter", PanelLayout.P(PanelLayout.Meter, 0.02f), 244f, 40f, A.ScreenBg, 6f);
            if (active != "R06" && active != "R08")
                A.Text(root, Done(b, "R08") ? "LÕI ỔN ĐỊNH" : r07 ? "CHỜ HIỆU CHỈNH" : "MÁY ĐO", PanelLayout.P(PanelLayout.Meter, 0.01f), 15f, A.Sky);

            A.Rect(root, "WatchSlotBox", PanelLayout.P(PanelLayout.WatchSlot, 0.03f), 228f, 52f, A.Paper, 10f);
            if (!(active == "R08" && Story.LocatorSlot.Enabled(b)))
            {
                A.Rect(root, "WatchSlotGap", A.At(PanelLayout.WatchSlot.x - 62f, PanelLayout.WatchSlot.y, 0.02f), 70f, 14f, A.Ink, 7f, 0f);
                A.Text(root, "khe đồng hồ", A.At(PanelLayout.WatchSlot.x + 44f, PanelLayout.WatchSlot.y, 0.02f), 15f, A.Ink);
            }

            if (NeedsTest(b, active)) TestButton(b, root, PanelLayout.TestM02, 40f);

            if (active != "R08")
            {
                bool done = Done(b, "R08");
                Gauge(root, "GaugeH", PanelLayout.GaugeH, "Nhiệt H", CalibrationGauge.HZone, CalibrationGauge.HRange, done ? 49f : CalibrationGauge.HRange.x);
                Gauge(root, "GaugeS", PanelLayout.GaugeS, "Ổn định S", CalibrationGauge.SZone, CalibrationGauge.SRange, done ? 92f : CalibrationGauge.SRange.x);
                Knob(root, "KnobP", PanelLayout.KnobP, "P", 0.65f);
                Knob(root, "KnobK", PanelLayout.KnobK, "K", 0.65f);
            }
        }

        static readonly string[] Roman = { "I", "II", "III" };

        /// <summary>Chốt bảo vệ I–III; mở thì xám và lùi ra ngoài vỏ.</summary>
        public static GameObject Latch(Transform parent, int i, bool open, string name = null)
        {
            var go = new GameObject(name ?? "LatchState_" + i);
            go.transform.SetParent(parent, false); go.transform.localPosition = LatchPos(i, open) + new Vector3(0f, 0f, 0.01f);
            LatchFace(go.transform, i, open);
            return go;
        }

        /// <summary>Mặt chốt (tròn, số La Mã) vẽ tại gốc của <paramref name="parent"/>.</summary>
        public static GameObject LatchFace(Transform parent, int i, bool open)
        {
            var go = A.Circle(parent, "Face", Vector3.zero, 28f, open ? A.Off : A.Clay);
            A.Text(go.transform, Roman[i], new Vector3(0f, 0f, -0.01f), 18f, A.Ink);
            return go;
        }

        public static Vector3 LatchPos(int i, bool open)
        {
            var p = PanelLayout.Latch[i];
            if (open) p += (p - PanelLayout.RingM02).normalized * 18f;
            return PanelLayout.P(p);
        }

        /// <summary>Đồng hồ đo (7): mặt trắng, vạch xanh là vùng đạt, kim xoay theo giá trị. Trả về trục kim.</summary>
        public static Transform Gauge(Transform parent, string name, Vector2 center, string label, Vector2 zone, Vector2 range, float value)
        {
            A.Circle(parent, name + "Bezel", PanelLayout.P(center, 0.027f), 77f, A.Brass, A.Line, 48);
            var go = A.Circle(parent, name, PanelLayout.P(center, 0.02f), 68f, A.Paper, 2f, 48);
            for (int i = 0; i <= 10; i++)   // vạch chia
            {
                float a = (Mathf.Lerp(115f, -115f, i / 10f) + 90f) * Mathf.Deg2Rad; var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                A.Segment(go.transform, "Tick", dir * A.U(i % 5 == 0 ? 40f : 45f) + Vector3.back * 0.003f, dir * A.U(49f) + Vector3.back * 0.003f, i % 5 == 0 ? 3f : 2f, A.InkSoft);
            }
            float a0 = GaugeAngle(zone.x, range) + 90f, a1 = GaugeAngle(zone.y, range) + 90f;
            A.Arc(go.transform, "Zone", new Vector3(0f, 0f, -0.004f), 50f, 64f, a0, a1, A.Ok);
            var needle = new GameObject("Needle").transform;
            needle.SetParent(go.transform, false); needle.localPosition = new Vector3(0f, 0f, -0.008f);
            A.Segment(needle, "Stick", Vector3.zero, new Vector3(0f, A.U(52f), 0f), 5f, A.Ink);
            A.Circle(needle, "Hub", new Vector3(0f, 0f, -0.002f), 6f, A.Ink, 0f);
            SetGauge(needle, value, range);
            A.Text(parent, label, A.At(center.x, center.y + 100f, 0.02f), 18f, A.Ink);
            return needle;
        }

        public static float GaugeAngle(float value, Vector2 range) => Mathf.Lerp(115f, -115f, Mathf.InverseLerp(range.x, range.y, value));
        public static void SetGauge(Transform needle, float value, Vector2 range) => needle.localRotation = Quaternion.Euler(0f, 0f, GaugeAngle(value, range));

        /// <summary>Núm vặn (6): thân nâu, vạch trắng chỉ giá trị (0–1 trên cung 270°). Trả về trục vạch.</summary>
        public static Transform Knob(Transform parent, string name, Vector2 center, string label, float t, float radius = 55f)
        {
            A.Circle(parent, name + "Collar", PanelLayout.P(center, 0.027f), radius + 6f, A.Brass, A.Line, 48);
            var go = A.Circle(parent, name, PanelLayout.P(center, 0.02f), radius - 2f, A.Wood, 2f, 48);
            var pointer = new GameObject("Pointer").transform;
            pointer.SetParent(go.transform, false); pointer.localPosition = new Vector3(0f, 0f, -0.006f);
            A.Segment(pointer, "Mark", new Vector3(0f, A.U(radius * 0.25f), 0f), new Vector3(0f, A.U(radius * 0.8f), 0f), 9f, A.Paper);
            SetKnob(pointer, t);
            if (!string.IsNullOrEmpty(label)) A.Text(parent, label, A.At(center.x, center.y + radius + 26f, 0.02f), 22f, A.Ink);
            return pointer;
        }

        public static void SetKnob(Transform pointer, float t) => pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(135f, -135f, Mathf.Clamp01(t)));

        // ---------------- M05 ----------------
        static void M05(RepairBay b, Transform root, string active)
        {
            A.Rect(root, "ScreenFrame", PanelLayout.P(PanelLayout.ScreenPos, 0.03f), 453f, 205f, A.Brass, 18f, 4f);
            A.Rect(root, "Screen", PanelLayout.P(PanelLayout.ScreenPos, 0.024f), 431f, 183f, A.ScreenBg, 12f, 2f);
            if (active != "R19" && active != "R20")
            {
                bool online = Done(b, "R20");
                A.Text(root, online ? "ONLINE" : Done(b, "R19") ? "CONFIG OK" : "OFFLINE", PanelLayout.P(PanelLayout.ScreenPos, 0.02f), 44f, online ? A.Sky : Done(b, "R19") ? A.Mint : A.Clay);
            }

            // đế chip (3)
            A.Rect(root, "SocketFrame", PanelLayout.P(PanelLayout.ChipSocket, 0.03f), 152f, 151f, A.Sage, 4f);
            A.Rect(root, "SocketRecess", PanelLayout.P(PanelLayout.ChipSocket, 0.025f), 90f, 90f, A.InkSoft, 4f, 2f);
            A.Circle(root, "SocketDot", A.At(PanelLayout.ChipSocket.x - 36f, PanelLayout.ChipSocket.y - 36f, 0.02f), 6f, A.Paper, 0f);
            if (active != "R18")
            {
                if (Done(b, "R18")) Chip(root, "Chip", PanelLayout.P(PanelLayout.ChipSocket, 0.01f), "C2", false, 0);
                else Cover(root, PanelLayout.P(PanelLayout.ChipSocket, 0.01f));
            }

            // núm (4)
            if (active != "R20")
            {
                bool done = Done(b, "R20");
                Knob(root, "Knob", PanelLayout.Knob, null, done ? 0.5f : 0.1f, 62f);
                A.Text(root, done ? "50" : "—", A.At(PanelLayout.Knob.x, 84f, 0.02f), 20f, A.Ink);
            }

            // công tắc A–F (1)
            var broken = BrokenSwitches(b.Seed);
            bool r17 = Done(b, "R17");
            int mask = SwitchMask(b);
            for (int i = 0; i < 6; i++)
            {
                A.Text(root, ((char)('A' + i)).ToString(), A.At(PanelLayout.Switch(i).x, 535f, 0.02f), 22f, A.Ink);
                A.Rect(root, "SwitchSeat_" + i, PanelLayout.P(PanelLayout.Switch(i), 0.04f), 60f, 140f, A.Recess, 10f, 2f);
                if (active == "R17" || active == "R19") continue;
                bool isBroken = !r17 && (i == broken[0] || i == broken[1]);
                bool on = !isBroken && (mask & (1 << i)) != 0;
                Switch(root, "SwitchState_" + i, PanelLayout.P(PanelLayout.Switch(i), 0.01f), on, isBroken);
                Lamp(root, i, on);
            }

            if (NeedsTest(b, active)) TestButton(b, root, PanelLayout.TestM05, 40f);

            // ký hiệu (5) và cần nguồn (6)
            if (active != "R20")
            {
                for (int s = 0; s < 3; s++)
                {
                    var key = A.Rect(root, "SymbolKey_" + s, PanelLayout.P(PanelLayout.SymbolButton(s), 0.02f), 64f, 64f, A.Paper, 10f);
                    A.Symbol(key.transform, "Icon", new Vector3(0f, 0f, -0.006f), s, 38f, A.Ink);
                }
                Slider(root, Done(b, "R20") ? 1f : 0f);
            }
        }

        /// <summary>Hai công tắc hỏng theo seed (một ở nhóm A–C, một ở nhóm D–F).</summary>
        public static int[] BrokenSwitches(int seed) => new[] { Mathf.Abs(seed % 3), 3 + Mathf.Abs((seed / 3) % 3) };

        /// <summary>Trạng thái gạt hiện tại của sáu công tắc (đã xong R19 thì là một nghiệm hợp lệ).</summary>
        public static int SwitchMask(RepairBay b)
        {
            if (Done(b, "R19")) { int sol = 0; for (int m = 0; m < 64; m++) if (ControlRules.LogicSatisfied(m)) sol = m; return sol; }
            return b.Machine != null && int.TryParse(b.Machine.PuzzleState("R19"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int saved) ? saved : 0;
        }

        /// <summary>Công tắc gạt như hình M05: thân trắng, khối cam ở trên là bật, khối nâu ở dưới là tắt; hỏng thì thân cháy sém.</summary>
        public static GameObject Switch(Transform parent, string name, Vector3 pos, bool on, bool broken)
        {
            var go = A.Rect(parent, name, pos, 50f, 128f, broken ? A.Burnt : A.Paper, 10f);
            A.Rect(go.transform, "Lever", Vector3.zero, 36f, 50f, on ? A.Accent : A.Wood, 3f, 2f);
            SetSwitch(go, on);
            if (broken)
            {
                var zig = new[] { new Vector2(34f, 30f), new Vector2(46f, 12f), new Vector2(36f, -2f), new Vector2(48f, -20f) };
                for (int i = 0; i + 1 < zig.Length; i++) A.Segment(go.transform, "Spark", new Vector3(A.U(zig[i].x), A.U(zig[i].y), -0.004f), new Vector3(A.U(zig[i + 1].x), A.U(zig[i + 1].y), -0.004f), 5f, A.Ink);
            }
            return go;
        }

        public static void SetSwitch(GameObject sw, bool on)
        {
            var lever = sw.transform.Find("Lever");
            if (lever == null) return;
            lever.localPosition = new Vector3(0f, A.U(on ? 28f : -28f), -0.006f);
            A.Tint(lever.gameObject, on ? A.Accent : A.Wood);
        }

        public static GameObject Lamp(Transform parent, int i, bool on, string name = null)
            => A.Circle(parent, name ?? "LampState_" + i, PanelLayout.P(PanelLayout.Lamp(i), 0.02f), 12f, on ? A.Ok : A.Off);

        /// <summary>Chip vuông đen, chữ giao thức, chấm chân số 1 ở góc trên trái (xoay theo <paramref name="turns"/>).</summary>
        public static GameObject Chip(Transform parent, string name, Vector3 pos, string protocol, bool burnt, int turns)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var body = A.Rect(go.transform, "Body", Vector3.zero, 78f, 78f, burnt ? A.Burnt : A.InkSoft, 4f);
            body.transform.localRotation = Quaternion.Euler(0f, 0f, -90f * turns);
            A.Rect(body.transform, "Pin1", new Vector3(A.U(-27f), A.U(27f), -0.006f), 14f, 14f, A.Paper, 2f, 0f);
            if (burnt) A.Circle(body.transform, "Bulge", new Vector3(A.U(10f), A.U(-8f), -0.006f), 18f, A.Clay, 2f);
            A.Text(go.transform, protocol, new Vector3(0f, 0f, -0.012f), 20f, burnt ? A.Off : A.Paper);
            return go;
        }

        public static GameObject Cover(Transform parent, Vector3 pos)
        {
            var go = A.Rect(parent, "Cover", pos, 120f, 120f, A.Wood, 10f);
            for (int i = 0; i < 4; i++) A.Circle(go.transform, "Screw", new Vector3(A.U(i % 2 == 0 ? -44f : 44f), A.U(i < 2 ? 44f : -44f), -0.006f), 6f, A.Board, 2f, 12);
            A.Text(go.transform, "NẮP KHE", new Vector3(0f, 0f, -0.01f), 15f, A.Paper);
            return go;
        }

        /// <summary>Cần nguồn (6): khe trắng dọc, tay cầm cam. t = 0 dưới, 1 trên.</summary>
        public static Transform Slider(Transform parent, float t)
        {
            A.Rect(parent, "SliderTrack", PanelLayout.P(PanelLayout.Slider, 0.02f), 28f, 160f, A.Paper, 4f);
            var h = A.Rect(parent, "SliderHandle", PanelLayout.P(PanelLayout.Slider, 0.01f), 78f, 18f, A.Accent, 9f, 0f).transform;
            SetSlider(h, t);
            return h;
        }

        public static void SetSlider(Transform handle, float t)
        {
            var p = handle.localPosition;
            handle.localPosition = new Vector3(p.x, A.At(0f, Mathf.Lerp(PanelLayout.Slider.y + 62f, PanelLayout.Slider.y - 62f, Mathf.Clamp01(t))).y, p.z);
        }
    }

    /// <summary>Thang đo của hai đồng hồ M02, lấy từ quy tắc hiệu chỉnh (Core).</summary>
    public static class CalibrationGauge
    {
        public static readonly Vector2 HRange = new Vector2(30f, 90f), SRange = new Vector2(0f, 100f);
        public static Vector2 HZone => new Vector2(CalibrationRules.HMin, CalibrationRules.HMax);
        public static Vector2 SZone => new Vector2(CalibrationRules.SMin, SRange.y);
    }
}
