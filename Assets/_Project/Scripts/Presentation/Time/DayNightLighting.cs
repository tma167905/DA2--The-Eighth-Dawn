using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.TimeSystem
{
    /// <summary>
    /// Ánh sáng ngày/đêm placeholder (S5.2): đèn Directional + ambient + màu nền camera, TÍNH LẠI từ TimeManager
    /// (Day/Phase/PhaseRemaining), chỉ làm mượt thị giác khi đổi pha. Không có logic game ở đây — thay skybox/đèn thật sau
    /// bằng cách đổi <see cref="DayNightLookSet"/> hoặc component này mà không đụng TimeManager.
    /// </summary>
    public sealed class DayNightLighting : MonoBehaviour
    {
        [SerializeField] Light sun;
        [SerializeField] Camera targetCamera;
        [SerializeField] float blendSharpness = 1.6f;   // ~2–3 s chuyển pha
        [SerializeField] DayNightLookSet look = new DayNightLookSet();

        static readonly int NightId = Shader.PropertyToID("_TedNight");
        Material _sky;
        TimeManager _time;
        float _night;       // 0 = ngày, 1 = đêm (đã làm mượt)
        bool _initialized;

        /// <summary>Skybox procedural tuỳ chọn (ART-S5): dùng bản sao để không sửa asset; null → màu nền đơn sắc như trước.</summary>
        public void SetSkyMaterial(Material m) { _sky = m != null ? new Material(m) : null; }

        void Start()
        {
            if (GameContext.Services == null || !GameContext.Services.TryGet(out _time)) { enabled = false; return; }
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (targetCamera == null) targetCamera = Camera.main;
            Apply(TargetNight(), true);
        }

        void OnDestroy() => Shader.SetGlobalFloat(NightId, 0f);

        // 0 ban ngày/mở ngày, 1 ban đêm/kết ngày/hết giờ — dẫn xuất từ pha hiện tại.
        float TargetNight() => (_time.Phase == DayPhase.Night || _time.Phase == DayPhase.DayEnd || _time.Phase == DayPhase.Expired) ? 1f : 0f;

        void Update()
        {
            if (_time == null) return;
            float target = TargetNight();
            if (!_initialized) { _night = target; _initialized = true; }
            else _night = Mathf.MoveTowards(_night, target, Time.unscaledDeltaTime * blendSharpness / 3f);
            Apply(_night, false);
        }

        void Apply(float night, bool force)
        {
            float s = Mathf.SmoothStep(0f, 1f, night);

            // Vị trí mặt trời theo tiến độ buổi sáng (0..1): thấp → cao → thấp. Đêm: trăng cố định.
            float dayProgress = 0.5f;
            if (_time.Phase == DayPhase.Day && _time.Pace.DaySeconds > 0f) dayProgress = 1f - _time.PhaseRemaining / _time.Pace.DaySeconds;
            float dayPitch = Mathf.Lerp(look.sunLowPitch, look.sunHighPitch, Mathf.Sin(Mathf.Clamp01(dayProgress) * Mathf.PI));

            if (sun != null)
            {
                sun.color = Color.Lerp(look.sunColor, look.moonColor, s);
                sun.intensity = Mathf.Lerp(look.sunIntensity, look.moonIntensity, s);
                sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(dayPitch, look.yaw, 0f), Quaternion.Euler(look.moonPitch, look.moonYaw, 0f), s);
            }
            // Ánh sáng môi trường ba tầng (trời, ngang, đất) để mặt khuất nắng vẫn có màu, không bệt.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(look.ambientDay, look.ambientNight, s);
            RenderSettings.ambientEquatorColor = Color.Lerp(look.ambientSideDay, look.ambientSideNight, s);
            RenderSettings.ambientGroundColor = Color.Lerp(look.ambientGroundDay, look.ambientGroundNight, s);
            Shader.SetGlobalFloat(NightId, s);   // cỏ và sương đọc giá trị này
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Color.Lerp(look.fogDay, look.fogNight, s);
            RenderSettings.fogDensity = Mathf.Lerp(look.fogDensityDay, look.fogDensityNight, s);
            if (_sky != null)
            {
                _sky.SetFloat("_Night", s);
                RenderSettings.skybox = _sky;
                if (targetCamera != null) targetCamera.clearFlags = CameraClearFlags.Skybox;
            }
            else if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = Color.Lerp(look.skyDay, look.skyNight, s);
            }
        }
    }

    /// <summary>Bộ thông số giao diện ngày/đêm (placeholder, màu theo tinh thần GDD §9.1: ấm ngày, xanh lam tối).</summary>
    [System.Serializable]
    public sealed class DayNightLookSet
    {
        public Color sunColor = new Color(1f, 0.94f, 0.83f);
        public float sunIntensity = 1.15f;
        public Color moonColor = new Color(0.60f, 0.70f, 1f);
        public float moonIntensity = 0.55f;
        public float sunLowPitch = 20f, sunHighPitch = 62f, moonPitch = 38f, yaw = -30f, moonYaw = -154f;   // trăng ở phía bắc, cùng hướng với hình trăng trên trời
        public Color ambientDay = new Color(0.64f, 0.70f, 0.80f), ambientSideDay = new Color(0.60f, 0.60f, 0.58f), ambientGroundDay = new Color(0.44f, 0.46f, 0.36f);
        public Color ambientNight = new Color(0.23f, 0.29f, 0.50f), ambientSideNight = new Color(0.19f, 0.23f, 0.40f), ambientGroundNight = new Color(0.11f, 0.13f, 0.22f);
        public Color skyDay = new Color(0.62f, 0.78f, 0.90f);
        public Color skyNight = new Color(0.04f, 0.05f, 0.11f);
        public Color fogDay = new Color(0.78f, 0.84f, 0.86f), fogNight = new Color(0.17f, 0.20f, 0.40f);
        public float fogDensityDay = 0.0022f, fogDensityNight = 0.004f;
    }
}
