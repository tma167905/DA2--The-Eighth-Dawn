using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;

namespace SevenDays.Presentation.Repair
{
    /// <summary>
    /// Linh kiện phẳng cho khoang M03, M04, M06. Các việc ở đây đặt tọa độ theo mét trên mặt bàn (khoảng ±1,45 × ±0,7),
    /// nên lớp này nhận kích thước theo mét rồi vẽ bằng <see cref="PanelArt"/>. Chỉ là hình, không có va chạm.
    /// </summary>
    static class FlatPart
    {
        /// <summary>Độ phóng của mặt bàn trên bảng và chỗ đặt gốc bàn.</summary>
        public const float Scale = 2.25f;
        public static readonly Vector3 Origin = new Vector3(0f, 0.29f, -0.06f);
        const float Line = 1.4f;

        static float Px(float m) => m / A.Px;

        /// <summary>Bóng và vệt sáng tính theo pixel bảng: thu lại cho khớp độ phóng của mặt bàn.</summary>
        static GameObject Fine(System.Func<GameObject> draw)
        {
            float old = A.Detail;
            A.Detail = 1f / Scale;
            try { return draw(); } finally { A.Detail = old; }
        }

        public static GameObject Box(Transform p, string name, Vector3 pos, float w, float h, Color c, float radius = -1f, bool outline = true)
            => Fine(() => A.Rect(p, name, pos, Px(w), Px(h), c, Px(radius < 0f ? Mathf.Min(0.03f, Mathf.Min(w, h) * 0.3f) : radius), outline ? Line : 0f));

        public static GameObject Disc(Transform p, string name, Vector3 pos, float r, Color c, bool outline = true)
            => Fine(() => A.Circle(p, name, pos, Px(r), c, outline ? Line : 0f, 48));

        public static GameObject Bolt(Transform p, string name, Vector3 pos, float r, Color c)
            => Fine(() => A.Hex6(p, name, pos, Px(r), c, Line));

        public static GameObject Ring(Transform p, string name, Vector3 pos, float rIn, float rOut, Color c)
            => Fine(() => A.Ring(p, name, pos, Px(rIn), Px(rOut), c, Line));

        public static void Stroke(Transform p, string name, Vector3 a, Vector3 b, float w, Color c) => A.Segment(p, name, a, b, Px(w), c);

        /// <summary>Hình cạnh 1 m không viền, để nơi gọi đổi kích thước bằng localScale (mực nước, đốm sáng).</summary>
        public static GameObject Unit(Transform p, string name, bool round, Color c)
            => round ? A.Circle(p, name, Vector3.zero, Px(0.5f), c, 0f, 48) : A.Rect(p, name, Vector3.zero, Px(1f), Px(1f), c, 0f, 0f);

        /// <summary>Chữ; <paramref name="size"/> theo thang cũ của <see cref="RepairBay.Label"/>. Ký hiệu hình học thì vẽ bằng nét.</summary>
        public static TextMesh Text(Transform p, string text, Vector3 pos, float size, Color c)
        {
            if (text.Length == 1 && Symbol(p, text[0], pos, size * 4.2f)) text = string.Empty;
            return A.Text(p, text, pos, size * 520f, c);
        }

        static bool Symbol(Transform p, char s, Vector3 pos, float size)
        {
            float h = size * 0.5f;
            switch (s)
            {
                case '●': Disc(p, "Symbol", pos, h * 0.9f, A.Ink, false); return true;
                case '■': Box(p, "Symbol", pos, size * 0.82f, size * 0.82f, A.Ink, 0f, false); return true;
                case '◆': Box(p, "Symbol", pos, size * 0.76f, size * 0.76f, A.Ink, 0f, false).transform.localRotation = Quaternion.Euler(0f, 0f, 45f); return true;
                case '▲':
                    float u = Px(h);
                    A.Poly(p, "Symbol", pos, "tri" + u.ToString("0.0"), new[] { new Vector2(0f, u), new Vector2(u * 0.95f, -u * 0.72f), new Vector2(-u * 0.95f, -u * 0.72f) }, A.Ink, 0f);
                    return true;
                case '✕':
                    Stroke(p, "Symbol", pos + new Vector3(-h, -h, 0f) * 0.8f, pos + new Vector3(h, h, 0f) * 0.8f, 0.022f, A.Paper);
                    Stroke(p, "Symbol", pos + new Vector3(-h, h, 0f) * 0.8f, pos + new Vector3(h, -h, 0f) * 0.8f, 0.022f, A.Paper);
                    return true;
                default: return false;
            }
        }

        // ---------------- linh kiện ----------------
        /// <summary>Cổng cắm dây: vành đồng, lòng tối.</summary>
        public static void Port(Transform p, string name, Vector3 pos, float r)
        {
            var go = Disc(p, name, pos, r, A.Brass);
            Disc(go.transform, "Hole", new Vector3(0f, 0f, -0.004f), r * 0.6f, A.InkSoft);
        }

        /// <summary>Đầu dây: cốt đồng và vỏ bọc màu.</summary>
        public static void WireTip(Transform p, Color sleeve)
        {
            Box(p, "Tip", Vector3.zero, 0.17f, 0.08f, A.Brass);
            Box(p, "Sleeve", new Vector3(0f, 0f, -0.004f), 0.07f, 0.11f, sleeve);
        }

        /// <summary>Cầu chì: ống kính, hai mũ đồng, dây chảy ở giữa.</summary>
        public static void Fuse(Transform p, bool burnt)
        {
            Box(p, "Glass", Vector3.zero, 0.13f, 0.27f, burnt ? A.Burnt : A.SkyPale, 0.04f);
            if (burnt)
            {
                Stroke(p, "Wire", new Vector3(0f, 0.08f, -0.004f), new Vector3(0.015f, 0.03f, -0.004f), 0.014f, A.Ink);
                Stroke(p, "Wire", new Vector3(0f, -0.08f, -0.004f), new Vector3(-0.015f, -0.03f, -0.004f), 0.014f, A.Ink);
            }
            else Stroke(p, "Wire", new Vector3(0f, 0.08f, -0.004f), new Vector3(0f, -0.08f, -0.004f), 0.014f, A.Accent);
            Box(p, "CapTop", new Vector3(0f, 0.12f, -0.008f), 0.15f, 0.07f, A.Brass);
            Box(p, "CapBottom", new Vector3(0f, -0.12f, -0.008f), 0.15f, 0.07f, A.Brass);
        }

        /// <summary>Bơm: thân tròn, cánh quạt, hai ống nối.</summary>
        public static void Pump(Transform p, bool broken)
        {
            Box(p, "Pipe", new Vector3(0f, 0f, 0.006f), 0.38f, 0.09f, A.Brass);
            Disc(p, "Body", Vector3.zero, 0.135f, broken ? A.Burnt : A.Teal);
            Disc(p, "Window", new Vector3(0f, 0f, -0.005f), 0.085f, broken ? A.InkSoft : A.SkyPale);
            for (int i = 0; i < 3; i++)
            {
                float a = (30f + i * 60f) * Mathf.Deg2Rad; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.065f;
                Stroke(p, "Blade", d + Vector3.back * 0.009f, -d + Vector3.back * 0.009f, 0.02f, broken ? A.Off : A.Wood);
            }
            Disc(p, "Hub", new Vector3(0f, 0f, -0.014f), 0.02f, A.Brass);
        }

        /// <summary>Cảm biến: hộp kim loại, mắt kính và chân cắm.</summary>
        public static void Sensor(Transform p, bool broken)
        {
            for (int i = -1; i <= 1; i++) Box(p, "Pin", new Vector3(i * 0.06f, -0.115f, 0.006f), 0.025f, 0.06f, A.Brass);
            Box(p, "Body", Vector3.zero, 0.26f, 0.2f, broken ? A.Burnt : A.Teal, 0.04f);
            Disc(p, "Bezel", new Vector3(0f, 0.01f, -0.005f), 0.075f, A.Brass);
            Disc(p, "Eye", new Vector3(0f, 0.01f, -0.010f), 0.05f, broken ? A.InkSoft : A.Sky);
        }

        /// <summary>Van tay quay: vành đồng năm nan.</summary>
        public static Transform Valve(Transform p, Vector3 pos, float r)
        {
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(p, false); wheel.localPosition = pos;
            for (int i = 0; i < 5; i++)
            {
                float a = (90f + i * 72f) * Mathf.Deg2Rad;
                Stroke(wheel, "Spoke", new Vector3(0f, 0f, -0.002f), new Vector3(Mathf.Cos(a) * r * 0.85f, Mathf.Sin(a) * r * 0.85f, -0.002f), r * 0.2f, i == 0 ? A.Accent : A.Wood);
            }
            Ring(wheel, "Rim", new Vector3(0f, 0f, -0.005f), r * 0.78f, r, A.Brass);
            Disc(wheel, "Hub", new Vector3(0f, 0f, -0.008f), r * 0.24f, A.Brass);
            return wheel;
        }
    }
}
