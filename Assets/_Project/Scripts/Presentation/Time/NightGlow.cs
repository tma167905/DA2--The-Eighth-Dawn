using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.TimeSystem
{
    /// <summary>
    /// Phát sáng theo ngày/đêm (ART-S5): đèn đường, ô cửa sổ, tinh thể. Chỉ là hiển thị — TÍNH LẠI từ pha của TimeManager mỗi khung
    /// (không giữ trạng thái gốc), làm mượt ~3 s như <see cref="DayNightLighting"/>. Gắn lên đối tượng có Renderer (phát sáng bằng
    /// MaterialPropertyBlock, material cần bật keyword _EMISSION) và/hoặc một Light (cường độ chỉ > 0 về đêm).
    /// </summary>
    public sealed class NightGlow : MonoBehaviour
    {
        [SerializeField] Renderer[] renderers;
        [SerializeField] Light lamp;
        [SerializeField] Color glowColor = Color.black;   // đen = lấy emission sẵn có của material
        [SerializeField] float emissionDay = 0f;
        [SerializeField] float emissionNight = 1.2f;
        [SerializeField] float lampNightIntensity = 2.2f;

        TimeManager _time;
        MaterialPropertyBlock _mpb;
        Color _base;
        float _night = -1f, _applied = -2f;

        public void Configure(Renderer[] rs, Light l, Color glow, float day, float night, float lampIntensity)
        {
            renderers = rs; lamp = l; glowColor = glow; emissionDay = day; emissionNight = night; lampNightIntensity = lampIntensity;
        }

        void Start()
        {
            if (GameContext.Services == null || !GameContext.Services.TryGet(out _time)) { enabled = false; return; }
            _mpb = new MaterialPropertyBlock();
            _base = glowColor;
            if (_base.maxColorComponent < 0.001f && renderers != null && renderers.Length > 0 && renderers[0] != null && renderers[0].sharedMaterial != null
                && renderers[0].sharedMaterial.HasProperty("_EmissionColor"))
                _base = renderers[0].sharedMaterial.GetColor("_EmissionColor");
            _night = Target();
            Apply(_night);
        }

        float Target() => NpcSchedule.IsNightPoint(_time.Phase) ? 1f : 0f;

        void Update()
        {
            if (_time == null) return;
            _night = Mathf.MoveTowards(_night, Target(), Time.unscaledDeltaTime / 3f);
            if (Mathf.Abs(_night - _applied) > 0.002f) Apply(_night);
        }

        void Apply(float n)
        {
            _applied = n;
            float s = Mathf.SmoothStep(0f, 1f, n);
            if (renderers != null)
            {
                var c = _base * Mathf.Lerp(emissionDay, emissionNight, s);
                _mpb.SetColor("_EmissionColor", c);
                foreach (var r in renderers) if (r != null) r.SetPropertyBlock(_mpb);
            }
            if (lamp != null) { lamp.intensity = lampNightIntensity * s; lamp.enabled = lamp.intensity > 0.02f; }
        }
    }
}
