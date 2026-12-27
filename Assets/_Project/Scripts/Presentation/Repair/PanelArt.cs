using System.Collections.Generic;
using UnityEngine;

namespace SevenDays.Presentation.Repair
{
    /// <summary>
    /// Hình phẳng cho bảng sửa chữa theo hình M01, M02, M05 ở chương 4 GDD: màu phẳng (bảng màu Cozy Whimsical Steampunk), viền nâu đậm, không texture.
    /// Tọa độ ghi theo pixel của hình thiết kế (bảng 1060 × 610, tâm 545, 320) để đối chiếu thẳng với hình; <see cref="At"/> đổi sang tọa độ cục bộ của bảng.
    /// z cục bộ: số âm là gần camera hơn. Bảng 0,06 · vùng 0,05 · cố định 0,03 · linh kiện 0 · đang kéo −0,03.
    /// </summary>
    public static class PanelArt
    {
        public static readonly Color
            Board = Hex(0xF5E6C8), Recess = Hex(0xE8D3AA), Ink = Hex(0x2F2A26), InkSoft = Hex(0x4B3A2A),
            Wood = Hex(0xA87956), Clay = Hex(0xD98B68), Accent = Hex(0xE8743B), Sky = Hex(0x9DC9DD), SkyPale = Hex(0xDDECF2),
            Sage = Hex(0xA8B99A), Mint = Hex(0x9BCBB8), Lilac = Hex(0xB8A6CE), Gold = Hex(0xF2C66D), Glow = Hex(0xF7DCA0),
            Ok = Hex(0x4E9A6A), Off = Hex(0xC4BCB1), ScreenBg = Hex(0x33454E), Paper = Hex(0xFFFBF2), Teal = Hex(0x2B7A78),
            Brass = Hex(0xDDA04C), BrassDark = Hex(0xA96F2F), Burnt = Hex(0x7A5A44), Oil = Hex(0xC98A2B);

        public const float CenterX = 545f, CenterY = 320f, BoardW = 1060f, BoardH = 610f;
        /// <summary>Đơn vị bảng trên một pixel hình.</summary>
        public const float Px = 7f / BoardW;
        public const float Line = 3f;
        /// <summary>Hệ số cho bóng đổ và vệt sáng khi vẽ trên một mặt đã phóng to (<see cref="FlatPart"/>).</summary>
        public static float Detail = 1f;

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        public static Vector3 At(float x, float y, float z = 0f) => new Vector3((x - CenterX) * Px, -(y - CenterY) * Px, z);
        public static float U(float px) => px * Px;

        // ---------------- vật liệu ----------------
        static Shader _shader;
        static readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();
        static readonly Dictionary<Color, Material> _glass = new Dictionary<Color, Material>();
        static Texture2D _shade;

        /// <summary>Dải sáng tối nhẹ từ trên xuống (v = 1 là phía sáng), nhân lên màu phẳng để linh kiện có khối.</summary>
        static Texture2D Shade
        {
            get
            {
                if (_shade != null) return _shade;
                const int n = 64;
                _shade = new Texture2D(1, n, TextureFormat.RGBA32, false) { name = "PanelShade", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < n; i++) { float k = Mathf.Lerp(0.80f, 1f, Mathf.SmoothStep(0f, 1f, i / (n * 0.8f))); _shade.SetPixel(0, i, new Color(k, k, k, 1f)); }
                _shade.Apply();
                return _shade;
            }
        }

        /// <summary>Màu trong suốt cho bóng đổ và vệt sáng; vẽ trước chữ, sau mọi hình đặc.</summary>
        static Material Glass(Color c)
        {
            if (_glass.TryGetValue(c, out var m) && m != null) return m;
            m = new Material(Shader.Find("Sprites/Default")) { name = "PanelGlass", color = c, renderQueue = 2950 };
            _glass[c] = m;
            return m;
        }

        static readonly Color ShadowColor = new Color(0.16f, 0.09f, 0.04f, 0.30f), ShineColor = new Color(1f, 1f, 0.94f, 0.42f);

        public static Material Mat(Color c)
        {
            if (_mats.TryGetValue(c, out var m) && m != null) return m;
            if (_shader == null) _shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            m = new Material(_shader) { name = "Panel_" + ColorUtility.ToHtmlStringRGB(c), enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Shade);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // hai mặt: không phụ thuộc hướng camera
            _mats[c] = m;
            return m;
        }

        // ---------------- font ----------------
        static Font _font;
        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.Load<Font>("Fonts/Nunito_700Bold");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        static Material _textMat;
        static Material TextMat
        {
            get
            {
                if (_textMat == null)
                {
                    var shader = Resources.Load<Shader>("Shaders/PanelText");
                    if (shader == null) return Font.material;
                    _textMat = new Material(shader) { name = "PanelText" };
                }
                _textMat.mainTexture = Font.material.mainTexture;
                return _textMat;
            }
        }

        // ---------------- mesh ----------------
        static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (_meshes.TryGetValue(key, out var m) && m != null) return m;
            m = make(); m.name = key; _meshes[key] = m;
            // v chạy theo chiều cao; bánh răng thì theo bán kính để khi quay vệt sáng không quay theo.
            var b = m.bounds; var v = m.vertices; var uv = new Vector2[v.Length];
            bool radial = key[0] == 'g';
            for (int i = 0; i < v.Length; i++)
                uv[i] = new Vector2(0.5f, radial ? 1f - 0.75f * new Vector2(v[i].x, v[i].y).magnitude / Mathf.Max(1e-5f, b.extents.y) : Mathf.InverseLerp(b.min.y, b.max.y, v[i].y));
            m.uv = uv;
            return m;
        }

        /// <summary>Đa giác hình sao quanh gốc (quạt từ tâm). Điểm tính bằng pixel hình.</summary>
        static Mesh Fan(IList<Vector2> px)
        {
            int n = px.Count;
            var v = new Vector3[n + 1]; var t = new int[n * 3];
            v[0] = Vector3.zero;
            for (int i = 0; i < n; i++) v[i + 1] = new Vector3(px[i].x * Px, px[i].y * Px, 0f);
            for (int i = 0; i < n; i++) { t[i * 3] = 0; t[i * 3 + 1] = 1 + (i + 1) % n; t[i * 3 + 2] = 1 + i; }
            var m = new Mesh { vertices = v, triangles = t };
            m.RecalculateBounds();
            return m;
        }

        static List<Vector2> CirclePts(float r, int seg, float startDeg = 90f)
        {
            var p = new List<Vector2>(seg);
            for (int i = 0; i < seg; i++) { float a = (startDeg + i * 360f / seg) * Mathf.Deg2Rad; p.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r)); }
            return p;
        }

        static Mesh CircleMesh(float r, int seg) => Cached($"c{r:0.#}_{seg}", () => Fan(CirclePts(r, seg)));

        static Mesh RingMesh(float rIn, float rOut, float a0 = 0f, float a1 = 360f)
            => Cached($"r{rIn:0.#}_{rOut:0.#}_{a0:0}_{a1:0}", () =>
            {
                int seg = Mathf.Max(6, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 6f));
                var v = new Vector3[(seg + 1) * 2]; var t = new int[seg * 6];
                for (int i = 0; i <= seg; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (float)seg) * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    v[i * 2] = d * rIn * Px; v[i * 2 + 1] = d * rOut * Px;
                }
                for (int i = 0; i < seg; i++)
                {
                    int k = i * 2;
                    // chiều kim đồng hồ khi nhìn từ camera (mặt trước của Unity)
                    t[i * 6] = k; t[i * 6 + 1] = k + 3; t[i * 6 + 2] = k + 1;
                    t[i * 6 + 3] = k; t[i * 6 + 4] = k + 2; t[i * 6 + 5] = k + 3;
                }
                var m = new Mesh { vertices = v, triangles = t };
                m.RecalculateBounds();
                return m;
            });

        static List<Vector2> RoundRectPts(float w, float h, float rad)
        {
            rad = Mathf.Clamp(rad, 0f, Mathf.Min(w, h) * 0.5f);
            var p = new List<Vector2>();
            float hx = w * 0.5f - rad, hy = h * 0.5f - rad;
            var corners = new[] { new Vector2(hx, hy), new Vector2(-hx, hy), new Vector2(-hx, -hy), new Vector2(hx, -hy) };
            int seg = rad > 0.5f ? 6 : 0;
            for (int c = 0; c < 4; c++)
            {
                if (seg == 0) { p.Add(corners[c] ); continue; }
                for (int i = 0; i <= seg; i++)
                {
                    float a = (c * 90f + i * 90f / seg) * Mathf.Deg2Rad;
                    p.Add(corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
                }
            }
            return p;
        }

        static Mesh RectMesh(float w, float h, float rad) => Cached($"q{w:0.#}_{h:0.#}_{rad:0.#}", () => Fan(RoundRectPts(w, h, rad)));

        static List<Vector2> GearPts(float rRoot, float rTip, int teeth)
        {
            var p = new List<Vector2>();
            float step = 360f / teeth;
            for (int i = 0; i < teeth; i++)
            {
                float a = 90f + i * step;
                // chân răng – sườn – đỉnh – sườn
                foreach (var (da, r) in new[] { (0f, rRoot), (step * 0.22f, rTip), (step * 0.5f, rTip), (step * 0.72f, rRoot) })
                {
                    float rad = (a + da) * Mathf.Deg2Rad;
                    p.Add(new Vector2(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r));
                }
            }
            return p;
        }

        static Mesh GearMesh(float rRoot, float rTip, int teeth) => Cached($"g{rRoot:0.#}_{rTip:0.#}_{teeth}", () => Fan(GearPts(rRoot, rTip, teeth)));

        static Mesh PolyMesh(string key, IList<Vector2> pts) => Cached("p" + key, () => Fan(pts));

        static List<Vector2> Grow(IList<Vector2> pts, float by)
        {
            var o = new List<Vector2>(pts.Count);
            foreach (var p in pts) o.Add(p + (p.sqrMagnitude > 0.0001f ? p.normalized * by : Vector2.zero));
            return o;
        }

        // ---------------- đối tượng ----------------
        /// <summary>Gắn một mesh màu phẳng làm con. Tên "Fill" để <see cref="Tint"/> tìm.</summary>
        static GameObject Piece(Transform parent, string name, Mesh mesh, Color color, float z) => Piece(parent, name, mesh, Mat(color), z);

        static GameObject Piece(Transform parent, string name, Mesh mesh, Material mat, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static GameObject Shape(Transform parent, string name, Vector3 pos, Mesh fill, Mesh outline, Color color, Color line)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Piece(go.transform, "Fill", fill, color, 0f);
            if (outline != null)
            {
                Piece(go.transform, "Outline", outline, line, 0.004f);
                Piece(go.transform, "Shadow", outline, Glass(ShadowColor), 0.0046f).transform.localPosition = new Vector3(U(3f), U(-6f), 0.0046f / Detail) * Detail;
            }
            return go;
        }

        public static GameObject Circle(Transform parent, string name, Vector3 pos, float r, Color color, float outline = Line, int seg = 40)
        {
            var go = Shape(parent, name, pos, CircleMesh(r, seg), outline > 0f ? CircleMesh(r + outline, seg) : null, color, Ink);
            if (outline > 0f && r >= 11f * Detail) Piece(go.transform, "Shine", RingMesh(r * 0.80f, r * 0.80f + Mathf.Clamp(r * 0.10f, 2f * Detail, 5f * Detail), 35f, 145f), Glass(ShineColor), -0.0015f);
            return go;
        }

        public static GameObject Hex6(Transform parent, string name, Vector3 pos, float r, Color color, float outline = 2f)
            => Shape(parent, name, pos, CircleMesh(r, 6), outline > 0f ? CircleMesh(r + outline, 6) : null, color, Ink);

        public static GameObject Ring(Transform parent, string name, Vector3 pos, float rIn, float rOut, Color color, float outline = Line)
        {
            var go = Shape(parent, name, pos, RingMesh(rIn, rOut), null, color, Ink);
            if (outline > 0f)
            {
                Piece(go.transform, "OutlineOut", RingMesh(rOut, rOut + outline), Ink, 0f);
                Piece(go.transform, "OutlineIn", RingMesh(Mathf.Max(0f, rIn - outline), rIn), Ink, 0f);
                Piece(go.transform, "Shadow", RingMesh(Mathf.Max(0f, rIn - outline), rOut + outline), Glass(ShadowColor), 0.004f).transform.localPosition = new Vector3(U(3f), U(-7f), 0.004f / Detail) * Detail;
                float w = rOut - rIn;
                if (w > 14f * Detail) Piece(go.transform, "Shine", RingMesh(rOut - w * 0.28f, rOut - w * 0.16f, 20f, 160f), Glass(ShineColor), -0.0015f);
            }
            return go;
        }

        /// <summary>Cung (vạch vùng đạt trên đồng hồ đo). Góc tính từ trục x, ngược chiều kim đồng hồ.</summary>
        public static GameObject Arc(Transform parent, string name, Vector3 pos, float rIn, float rOut, float a0, float a1, Color color)
            => Shape(parent, name, pos, RingMesh(rIn, rOut, Mathf.Min(a0, a1), Mathf.Max(a0, a1)), null, color, Ink);

        public static GameObject Rect(Transform parent, string name, Vector3 pos, float w, float h, Color color, float radius = 6f, float outline = Line)
        {
            var go = Shape(parent, name, pos, RectMesh(w, h, radius), outline > 0f ? RectMesh(w + outline * 2f, h + outline * 2f, radius + outline) : null, color, Ink);
            if (outline > 0f && h >= 30f * Detail && w > radius * 2f + 16f * Detail)
                Piece(go.transform, "Shine", RectMesh(w - radius * 2f - 8f * Detail, 3f * Detail, 1.5f * Detail), Glass(ShineColor), 0f).transform.localPosition = new Vector3(0f, U(h * 0.5f - 6f * Detail), -0.0015f);
            return go;
        }

        public static GameObject Gear(Transform parent, string name, Vector3 pos, float rRoot, float rTip, int teeth, Color color, float hole)
        {
            var go = Shape(parent, name, pos, GearMesh(rRoot, rTip, teeth), Cached($"g{rRoot:0.#}_{rTip:0.#}_{teeth}_o", () => Fan(Grow(GearPts(rRoot, rTip, teeth), Line))), color, Ink);
            // rãnh tiện và các lỗ giảm trọng, chỉ để nhìn ra bánh răng kim loại
            var dark = Color.Lerp(color, Ink, 0.35f);
            Piece(go.transform, "Groove", RingMesh(rRoot * 0.80f, rRoot * 0.86f), dark, -0.002f);
            if (rRoot > 60f)
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    Piece(go.transform, "Bore", CircleMesh(rRoot * 0.12f, 20), dark, 0f).transform.localPosition = new Vector3(Mathf.Cos(a) * U(rRoot * 0.56f), Mathf.Sin(a) * U(rRoot * 0.56f), -0.002f);
                }
            if (hole > 0f) Circle(go.transform, "Hole", new Vector3(0f, 0f, -0.004f), hole, Board, Line, 24);
            return go;
        }

        public static GameObject Poly(Transform parent, string name, Vector3 pos, string key, IList<Vector2> pts, Color color, float outline = Line)
            => Shape(parent, name, pos, PolyMesh(key, pts), outline > 0f ? PolyMesh(key + "_o" + outline, Grow(pts, outline)) : null, color, Ink);

        /// <summary>Đoạn thẳng (pixel hình), không viền.</summary>
        public static GameObject Segment(Transform parent, string name, Vector3 a, Vector3 b, float widthPx, Color color)
        {
            var d = b - a;
            float len = new Vector2(d.x, d.y).magnitude;
            var go = Piece(parent, name, RectMesh(len / Px + widthPx, widthPx, widthPx * 0.5f), color, 0f);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return go;
        }

        /// <summary>Đường gấp khúc nối các điểm (pixel hình).</summary>
        public static void Polyline(Transform parent, string name, IList<Vector2> px, float z, float widthPx, Color color)
        {
            for (int i = 0; i + 1 < px.Count; i++) Segment(parent, name + "_" + i, At(px[i].x, px[i].y, z), At(px[i + 1].x, px[i + 1].y, z), widthPx, color);
        }

        /// <summary>Khung nét đứt (chỗ thả linh kiện).</summary>
        public static GameObject Dashed(Transform parent, string name, Vector3 pos, float w, float h, Color color, float dash = 12f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            void Edge(Vector2 a, Vector2 b)
            {
                float len = Vector2.Distance(a, b); int n = Mathf.Max(1, Mathf.RoundToInt(len / (dash * 2f)));
                for (int i = 0; i < n; i++)
                {
                    var p0 = Vector2.Lerp(a, b, (i * 2f) / (n * 2f)); var p1 = Vector2.Lerp(a, b, (i * 2f + 1f) / (n * 2f));
                    Segment(go.transform, "Dash", new Vector3(p0.x * Px, p0.y * Px, 0f), new Vector3(p1.x * Px, p1.y * Px, 0f), 3f, color);
                }
            }
            float x = w * 0.5f, y = h * 0.5f;
            Edge(new Vector2(-x, y), new Vector2(x, y)); Edge(new Vector2(x, y), new Vector2(x, -y));
            Edge(new Vector2(x, -y), new Vector2(-x, -y)); Edge(new Vector2(-x, -y), new Vector2(-x, y));
            return go;
        }

        /// <summary>Chữ trên bảng; <paramref name="px"/> là chiều cao chữ theo pixel hình.</summary>
        public static TextMesh Text(Transform parent, string text, Vector3 pos, float px, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font; go.GetComponent<MeshRenderer>().sharedMaterial = TextMat;
            tm.fontSize = 96; tm.characterSize = px * Px * 10f / 96f / 0.72f;
            tm.anchor = anchor; tm.alignment = TextAlignment.Center; tm.color = color; tm.text = text;
            return tm;
        }

        /// <summary>Ký hiệu △ ○ □ vẽ bằng nét (font không có sẵn các ký tự này). 0 = △, 1 = ○, 2 = □.</summary>
        public static GameObject Symbol(Transform parent, string name, Vector3 pos, int symbol, float size, Color color, float stroke = 5f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            float h = size * 0.5f;
            if (symbol == 1) { Piece(go.transform, "Ring", RingMesh(h - stroke, h), color, 0f); return go; }
            var pts = symbol == 0
                ? new[] { new Vector2(0f, h), new Vector2(h * 0.95f, -h * 0.72f), new Vector2(-h * 0.95f, -h * 0.72f) }
                : new[] { new Vector2(-h * 0.85f, h * 0.85f), new Vector2(h * 0.85f, h * 0.85f), new Vector2(h * 0.85f, -h * 0.85f), new Vector2(-h * 0.85f, -h * 0.85f) };
            for (int i = 0; i < pts.Length; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Length];
                Segment(go.transform, "Stroke", new Vector3(a.x * Px, a.y * Px, 0f), new Vector3(b.x * Px, b.y * Px, 0f), stroke, color);
            }
            return go;
        }

        /// <summary>Tinh thể năm cạnh như hình M02 (đỉnh nhọn ở trên). <paramref name="scale"/> = 1 là cỡ trong hình.</summary>
        public static GameObject Crystal(Transform parent, string name, Vector3 pos, float scale, Color color, bool cracked)
        {
            var pts = new[] { new Vector2(0f, 102f), new Vector2(65f, 15f), new Vector2(45f, -105f), new Vector2(-45f, -105f), new Vector2(-65f, 15f) };
            for (int i = 0; i < pts.Length; i++) pts[i] *= scale;
            var go = Poly(parent, name, pos, "crystal" + scale.ToString("0.00"), pts, color);
            // vết nứt (lõi cũ) hoặc mặt cắt (lõi mới)
            var line = cracked
                ? new[] { new Vector2(0f, 102f), new Vector2(-20f, 30f), new Vector2(10f, -20f), new Vector2(-8f, -105f) }
                : new[] { new Vector2(0f, 102f), new Vector2(-12f, 20f), new Vector2(0f, -105f) };
            for (int i = 0; i + 1 < line.Length; i++)
                Segment(go.transform, "Facet", new Vector3(line[i].x * scale * Px, line[i].y * scale * Px, -0.003f), new Vector3(line[i + 1].x * scale * Px, line[i + 1].y * scale * Px, -0.003f), cracked ? 3f : 2f, cracked ? Ink : InkSoft);
            return go;
        }

        public static void Tint(GameObject shape, Color c)
        {
            if (shape == null) return;
            var fill = shape.transform.Find("Fill");
            var r = fill != null ? fill.GetComponent<MeshRenderer>() : shape.GetComponentInChildren<MeshRenderer>();
            if (r != null) r.sharedMaterial = Mat(c);
        }

        /// <summary>Vùng đang làm việc: nền vàng nhạt sau linh kiện để người chơi biết nhìn vào đâu.</summary>
        public static GameObject Focus(Transform parent, float cx, float cy, float w, float h, bool round = false)
        {
            var pos = At(cx, cy, 0.05f);
            return round ? Circle(parent, "Focus", pos, w * 0.5f, Glow, 0f, 56) : Rect(parent, "Focus", pos, w, h, Glow, 22f, 0f);
        }
    }
}
