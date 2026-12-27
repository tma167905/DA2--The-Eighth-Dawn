using System.Collections.Generic;
using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Đêm "ngày 3" ở A01 (GDD v3.4 §4.2, §10.2), giống đêm thứ bảy trong nhật ký: đồng hồ làng vốn chạy ngược thì đứng im, và bóng của
    /// Casper (bản sao model màu đen) đi chậm hơn nửa nhịp. Chỉ là hình: không cờ, không lưu, tính lại từ ngày và pha mỗi khung.
    /// </summary>
    public sealed class LastNightPhenomenon : MonoBehaviour
    {
        public const float ShadowDelay = 0.3f;
        const float MinuteDegreesPerSecond = 6f;   // kim phút quay một vòng mỗi phút giờ game, ngược chiều kim

        [SerializeField] Transform hourHand, minuteHand;

        TimeManager _time;
        WatchTracker _watch;
        bool _frozen;
        float _frozenAt;

        Animator _source;
        GameObject _shadow;
        Animator _shadowAnim;
        readonly List<Material> _materials = new List<Material>();
        readonly Queue<(float t, Vector3 pos, Quaternion rot, float speed)> _trail = new Queue<(float, Vector3, Quaternion, float)>();
        static readonly int Speed = Animator.StringToHash("CasperSpeed");

        void Start()
        {
            var s = GameContext.Services;
            if (s != null) { s.TryGet(out _time); s.TryGet(out _watch); }
        }

        /// <summary>Đêm cuối: ngày chơi cuối cùng, đang ban đêm.</summary>
        public static bool IsLastNight(int day, DayPhase phase) => day == TimeManager.TotalDays && phase == DayPhase.Night;

        void Update()
        {
            if (_time == null) return;
            bool active = (_watch == null || _watch.TrapEnabled) && IsLastNight(_time.Day, _time.Phase);
            TickClock(active);
            if (active) TickShadow(); else ClearShadow();
        }

        void TickClock(bool active)
        {
            if (active && !_frozen) { _frozen = true; _frozenAt = _time.ActiveSeconds; }
            else if (!active) _frozen = false;
            float t = _frozen ? _frozenAt : _time.ActiveSeconds;
            float minute = -t * MinuteDegreesPerSecond;   // chạy ngược (bản đồ A01: "đồng hồ chạy ngược")
            if (minuteHand != null) minuteHand.localRotation = Quaternion.Euler(0f, 0f, minute);
            if (hourHand != null) hourHand.localRotation = Quaternion.Euler(0f, 0f, minute / 12f);
        }

        void TickShadow()
        {
            if (_source == null) _source = FindCasper();
            if (_source == null) return;
            if (_shadow == null) BuildShadow();

            var src = _source.transform;
            float now = Time.time;
            _trail.Enqueue((now, src.position, src.rotation, _source.GetFloat(Speed)));
            var pose = _trail.Peek();
            while (_trail.Count > 1 && now - _trail.Peek().t >= ShadowDelay) pose = _trail.Dequeue();
            _shadow.transform.SetPositionAndRotation(pose.pos, pose.rot);
            if (_shadowAnim != null) _shadowAnim.SetFloat(Speed, pose.speed);
        }

        static Animator FindCasper()
        {
            var player = FindFirstObjectByType<Player.PlayerController>();
            if (player == null) return null;
            foreach (var a in player.transform.root.GetComponentsInChildren<Animator>()) return a;
            return null;
        }

        void BuildShadow()
        {
            _shadow = Instantiate(_source.gameObject);
            _shadow.name = "Casper_Shadow";
            _shadowAnim = _shadow.GetComponent<Animator>();
            foreach (var r in _shadow.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = new Material(mats[i]) { name = "Shadow" };
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.black);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", Color.black);
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                    mats[i] = m; _materials.Add(m);
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _trail.Clear();
        }

        void ClearShadow()
        {
            if (_shadow != null) Destroy(_shadow);
            _shadow = null; _shadowAnim = null; _source = null;
            foreach (var m in _materials) if (m != null) Destroy(m);
            _materials.Clear();
            _trail.Clear();
        }

        void OnDestroy() => ClearShadow();
    }
}
