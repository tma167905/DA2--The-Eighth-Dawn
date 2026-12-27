using SevenDays.Core;
using SevenDays.Presentation.Player;
using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Bảng tên nhân vật/địa điểm: lấy chữ của TextMesh cùng vật rồi để HUD vẽ, nên cỡ chữ không đổi theo khoảng cách,
    /// luôn quay về người xem, mờ dần khi ở xa và ẩn khi có tường che.
    /// </summary>
    [RequireComponent(typeof(TextMesh))]
    public sealed class WorldLabel : MonoBehaviour
    {
        [SerializeField, Tooltip("Quá khoảng cách này (m, tính từ camera) thì ẩn hẳn.")] float maxDistance = 18f;

        const float FadeRange = 4f, CheckEvery = 0.12f, FadeSpeed = 6f;
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        readonly WorldLabelEntry _entry = new WorldLabelEntry();
        WorldLabelState _state;
        float _nextCheck, _target;

        void Awake()
        {
            _entry.Text = GetComponent<TextMesh>().text;
            if (TryGetComponent(out MeshRenderer text)) text.enabled = false;
        }

        void Start()
        {
            if (GameContext.Services == null || !GameContext.Services.TryGet(out _state)) { enabled = false; return; }
            _state.Entries.Add(_entry);
        }

        void OnEnable() { if (_state != null && !_state.Entries.Contains(_entry)) _state.Entries.Add(_entry); }
        void OnDisable() { _entry.Alpha = 0f; _state?.Entries.Remove(_entry); }

        void LateUpdate()
        {
            _entry.Position = transform.position;
            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + CheckEvery;
                var cam = Camera.main;
                _target = cam == null ? 0f : Mathf.Clamp01((maxDistance - Vector3.Distance(cam.transform.position, transform.position)) / FadeRange);
                if (_target > 0f && Blocked(cam.transform.position)) _target = 0f;
            }
            _entry.Alpha = Mathf.MoveTowards(_entry.Alpha, _target, FadeSpeed * Time.unscaledDeltaTime);
        }

        bool Blocked(Vector3 eye)
        {
            var to = transform.position - eye;
            int n = Physics.RaycastNonAlloc(eye, to.normalized, Hits, Mathf.Max(0f, to.magnitude - 0.3f), ~LayerMask.GetMask(SevenDays.Core.GameLayers.CameraBlock), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var hit = Hits[i].transform;
                if (transform.parent != null && hit.IsChildOf(transform.parent)) continue;
                if (hit.GetComponentInParent<PlayerController>() != null) continue;
                return true;
            }
            return false;
        }
    }
}
