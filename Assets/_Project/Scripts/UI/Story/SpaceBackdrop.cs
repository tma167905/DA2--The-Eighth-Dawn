using UnityEngine;

namespace SevenDays.UI.Story
{
    /// <summary>
    /// Nền trời sao cho bốn kết thúc: dải thiên hà tạo một lần bằng nhiễu, sao vẽ rời để luôn nét và nhấp nháy nhẹ.
    /// Chỉ vẽ trong OnGUI; tạo khi cần lần đầu nên không tốn gì lúc đang chơi.
    /// </summary>
    sealed class SpaceBackdrop
    {
        const int W = 512, H = 288, StarCount = 260;

        struct Star { public Vector2 at; public float size, phase, speed; public Color color; }

        Texture2D _galaxy, _star, _shade;
        Star[] _stars;

        public void Draw()
        {
            if (_galaxy == null) Build();
            float sw = Screen.width, sh = Screen.height, t = Time.unscaledTime;
            var old = GUI.color;

            // Trôi rất chậm để nền không đứng im; ảnh rộng hơn màn 12 % nên không hở mép.
            GUI.color = Color.white;
            float zoom = 1.12f, dx = Mathf.Sin(t * 0.021f) * 0.05f * sw, dy = Mathf.Cos(t * 0.017f) * 0.05f * sh;
            GUI.DrawTexture(new Rect(sw * (1f - zoom) * 0.5f + dx, sh * (1f - zoom) * 0.5f + dy, sw * zoom, sh * zoom), _galaxy, ScaleMode.ScaleAndCrop, false);

            foreach (var s in _stars)
            {
                var c = s.color;
                c.a *= 0.65f + 0.35f * Mathf.Sin(t * s.speed + s.phase);
                GUI.color = c;
                float d = s.size * sh / 720f;
                GUI.DrawTexture(new Rect(s.at.x * sw - d * 0.5f + dx * 0.4f, s.at.y * sh - d * 0.5f + dy * 0.4f, d, d), _star);
            }

            // Tối dịu ở giữa cho dễ đọc chữ.
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(-sw * 0.05f, -sh * 0.1f, sw * 1.1f, sh * 1.1f), _shade);
            GUI.color = old;
        }

        public void Release()
        {
            foreach (var t in new[] { _galaxy, _star, _shade }) if (t != null) Object.Destroy(t);
            _galaxy = _star = _shade = null;
        }

        void Build()
        {
            var rng = new System.Random(8);
            float R() => (float)rng.NextDouble();

            _galaxy = New(W, H);
            var px = new Color[W * H];
            Color deep = new Color(0.012f, 0.016f, 0.050f), violet = new Color(0.34f, 0.17f, 0.52f), blue = new Color(0.08f, 0.26f, 0.50f), core = new Color(0.95f, 0.66f, 0.52f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x - W * 0.5f) / H, v = (y - H * 0.5f) / H;
                    float along = u * 0.90f + v * 0.44f, off = v * 0.90f - u * 0.44f;   // dải ngân hà nằm chéo
                    float warp = Fbm(along * 2.2f + 11f, off * 2.2f + 5f, 3) - 0.5f;
                    off += warp * 0.34f;
                    float band = Mathf.Exp(-off * off * 14f), heart = Mathf.Exp(-off * off * 70f) * Mathf.Exp(-along * along * 1.6f);
                    float cloud = Fbm(along * 3.4f + 40f + warp, off * 5f + 20f, 5), dust = Mathf.Clamp01((Fbm(along * 5f + 70f, off * 9f + 33f, 4) - 0.46f) * 4f);
                    var c = deep + Color.Lerp(blue, violet, Mathf.Clamp01((Fbm(u * 1.6f + 90f, v * 1.6f + 60f, 2) - 0.3f) * 2.5f)) * (0.10f + band * Mathf.Clamp01(cloud * 1.9f - 0.35f));
                    c += core * (heart * cloud * 0.75f);
                    c *= 1f - 0.62f * dust * band;
                    float grain = (R() - 0.5f) * 0.012f;   // hạt mịn, tránh vệt màu trên vùng tối
                    px[y * W + x] = new Color(c.r + grain, c.g + grain, c.b + grain, 1f);
                }
            _galaxy.SetPixels(px); _galaxy.Apply();

            _star = Radial(32, d => Mathf.Pow(Mathf.Clamp01(1f - d), 3f), Color.white);
            _shade = Radial(64, d => 0.62f * Mathf.SmoothStep(1f, 0f, d), new Color(0.01f, 0.01f, 0.04f));

            _stars = new Star[StarCount];
            for (int i = 0; i < StarCount; i++)
            {
                float big = Mathf.Pow(R(), 6f), tint = R();
                _stars[i] = new Star
                {
                    at = new Vector2(R() * 1.1f - 0.05f, R() * 1.1f - 0.05f), size = 3f + big * 13f, phase = R() * 6.28f, speed = 0.4f + R() * 1.3f,
                    color = Color.Lerp(tint < 0.7f ? new Color(0.78f, 0.86f, 1f) : new Color(1f, 0.86f, 0.70f), Color.white, 0.4f) * new Color(1f, 1f, 1f, 0.55f + 0.45f * R()),
                };
            }
        }

        static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (int i = 0; i < octaves; i++) { sum += Mathf.PerlinNoise(x, y) * amp; total += amp; amp *= 0.5f; x = x * 2f + 17.3f; y = y * 2f + 9.1f; }
            return sum / total;
        }

        static Texture2D New(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };

        static Texture2D Radial(int n, System.Func<float, float> alpha, Color c)
        {
            var t = New(n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    t.SetPixel(x, y, new Color(c.r, c.g, c.b, alpha(Mathf.Min(1f, new Vector2(x / (n - 1f) - 0.5f, y / (n - 1f) - 0.5f).magnitude * 2f))));
            t.Apply();
            return t;
        }
    }
}
