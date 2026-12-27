using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.CameraSystem
{
    public enum CameraMode
    {
        Exploration = 0,   // góc nhìn thứ ba sau lưng nhân vật
        Anchored = 1,      // cố định theo CameraAnchor (sửa chữa 1st-person, xem cận cảnh) — GDD §9.4
        Locked = 2,        // hội thoại/cutscene: giữ nguyên tại Anchor, không điều khiển
    }

    /// <summary>
    /// Điều phối camera: orbit khám phá + chuyển mượt sang/khỏi Anchor cố định. Không có camera tự do.
    /// Đặt trên GameObject Camera. Ẩn nhân vật/khóa điều khiển khi Anchored (qua sự kiện ModeChanged).
    /// </summary>
    public sealed class CameraDirector : MonoBehaviour
    {
        [SerializeField] PlayerConfig config;
        [SerializeField] Transform followTarget;     // Anchors/CameraTarget của Player
        [SerializeField] Camera cam;

        IGameInput _input;
        float _yaw, _pitch;
        float _blend;                // 0 = orbit, 1 = anchor
        Transform _anchor;
        Vector3 _smoothedPivot;
        bool _hasPivot;
        float _anchoredNearClip = 0.3f;

        public CameraMode Mode { get; private set; } = CameraMode.Exploration;
        public bool IsBlending => Mathf.Abs(_blend - TargetBlend) > 0.001f;
        float TargetBlend => Mode == CameraMode.Exploration ? 0f : 1f;

        /// <summary>Hướng nhìn ngang (yaw) hiện tại — để các hệ thống khác dùng nếu cần.</summary>
        public float Yaw => _yaw;

        public event System.Action<CameraMode> ModeChanged;

        void Awake()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam != null) _anchoredNearClip = cam.nearClipPlane;
        }

        void Start()
        {
            var services = GameContext.Services;
            if (services == null || !services.TryGet(out _input))
                Debug.LogError("[CameraDirector] Thiếu IGameInput (GameRoot chưa chạy?).", this);
            if (followTarget != null)
            {
                _yaw = followTarget.eulerAngles.y;
                _pitch = 15f;
            }
            if (cam != null) cam.fieldOfView = config.fov;
        }

        /// <summary>Đặt camera ngay sau lưng người chơi theo hướng yaw (sau khi dịch chuyển), không lướt.</summary>
        public void SnapBehindPlayer(float yaw)
        {
            SetYaw(yaw);
            _hasPivot = false;
        }

        float _yawOffset;   // lệch so với hướng mặt nhân vật
        void SetYaw(float yaw)
        {
            _yaw = yaw;
            _yawOffset = followTarget != null ? Mathf.DeltaAngle(followTarget.eulerAngles.y, yaw) : 0f;
        }

        /// <summary>Góc nhìn dọc của camera khi đứng ở khoang sửa (để khoang canh bảng vừa khung hình).</summary>
        public float AnchoredFov => config != null ? config.anchoredFov : 55f;

        public void EnterAnchored(Transform anchor) => SetMode(CameraMode.Anchored, anchor);
        public void EnterLocked(Transform anchor) => SetMode(CameraMode.Locked, anchor);

        public void ExitToExploration()
        {
            if (_anchor != null) SetYaw(_anchor.eulerAngles.y); // tiếp tục từ hướng nhìn của anchor
            SetMode(CameraMode.Exploration, null, keepAnchorForBlend: true);
        }

        void SetMode(CameraMode mode, Transform anchor, bool keepAnchorForBlend = false)
        {
            if (!keepAnchorForBlend) _anchor = anchor;
            if (Mode == mode) return;
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }

        /// <summary>Menu, túi đồ và đồng hồ bấm được bằng chuột nên phải thả con trỏ.</summary>
        static bool NeedsCursor()
        {
            if (Input.InputSystemGameInput.FreePointer) return true;
            var s = GameContext.Services;
            if (s == null) return false;
            return (s.TryGet(out GameStateStack state) && state.Current == GameState.Paused) || (s.TryGet(out BagWatchState bag) && bag.Mode != BagWatchMode.None);
        }

        void LateUpdate()
        {
            if (followTarget == null || cam == null) return;
            float dt = Time.unscaledDeltaTime;

            // Camera sau lưng nhân vật: chuột xoay người bao nhiêu thì camera xoay đúng bấy nhiêu trong cùng khung hình (không trễ).
            // Chỉ phần lệch còn lại sau khi rời góc cố định mới được lướt dần về 0. Pitch không đổi.
            if (Mode == CameraMode.Exploration)
            {
                _yawOffset *= Mathf.Exp(-FollowYawSharpness * dt);
                _yaw = followTarget.eulerAngles.y + _yawOffset;
                _pitch = FixedPitch;
            }

            // Cursor: khóa khi khám phá, hiện khi tương tác (chỉnh cho Editor/Build).
            bool exploring = Mode == CameraMode.Exploration && !IsBlending && _blend <= 0.001f;
            if (exploring && NeedsCursor()) exploring = false;
            Cursor.lockState = exploring ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !exploring;

            _blend = Mathf.MoveTowards(_blend, TargetBlend, dt / Mathf.Max(0.05f, config.blendSeconds));
            float eased = Mathf.SmoothStep(0f, 1f, _blend);
            // Khi camera phải sát nhân vật, near plane nhỏ tránh cắt xuyên mép tường.
            // Khôi phục thiết lập camera đã có khi vào góc sửa chữa cố định.
            cam.nearClipPlane = Mathf.Lerp(Mathf.Min(0.08f, _anchoredNearClip), _anchoredNearClip, eased);

            ComputeOrbitPose(dt, out Vector3 orbitPos, out Quaternion orbitRot);
            Vector3 pos = orbitPos; Quaternion rot = orbitRot; float fov = config.fov;

            if (_anchor != null && eased > 0f)
            {
                pos = Vector3.Lerp(orbitPos, _anchor.position, eased);
                rot = Quaternion.Slerp(orbitRot, _anchor.rotation, eased);
                fov = Mathf.Lerp(config.fov, config.anchoredFov, eased);
                if (Mode == CameraMode.Exploration)
                    pos = ResolveCameraPosition(followTarget.position, pos, CollisionRadius(fov), LayerMask.GetMask(GameLayers.WorldGeometry, "Default"));
            }
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
        }

        const float FixedPitch = 16f;
        const float FollowYawSharpness = 7f;

        void ComputeOrbitPose(float dt, out Vector3 pos, out Quaternion rot)
        {
            Vector3 targetPivot = followTarget.position;
            bool snap = !_hasPivot;
            if (snap) { _smoothedPivot = targetPivot; _hasPivot = true; }
            _smoothedPivot = Vector3.Lerp(_smoothedPivot, targetPivot, 1f - Mathf.Exp(-config.cameraFollowSharpness * dt));

            rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 back = rot * Vector3.back;
            // Pivot làm mượt có thể nằm bên kia vách khi rẽ góc: cast từ pivot thật.
            Vector3 desired = _smoothedPivot + back * config.cameraDistance;
            int mask = LayerMask.GetMask(GameLayers.WorldGeometry, "Default");
            float radius = CollisionRadius(config.fov);
            // Nhà, cây, cỗ máy luôn hiển thị; camera dừng trước hình thật của chúng (layer CameraBlock) thay vì làm chúng biến mất.
            Vector3 hard = ResolveCameraPosition(targetPivot, desired, radius, mask, Boundary);
            Vector3 solid = ResolveCameraPosition(targetPivot, desired, radius, LayerMask.GetMask(GameLayers.CameraBlock), AnyCollider);
            float dHard = (hard - targetPivot).magnitude;
            float dist = Mathf.Min(dHard, (solid - targetPivot).magnitude);
            // Đi ngang qua góc nhà thì khoảng cách đổi đột ngột: kéo lại nhanh, nhả ra chậm để hình không giật.
            // Vách ranh giới thì vẫn chặn ngay, không cho camera lọt ra ngoài dù một khung hình.
            _dist = snap ? dist : Mathf.Lerp(_dist, dist, 1f - Mathf.Exp(-(dist < _dist ? PullInSharpness : PushOutSharpness) * dt));
            _dist = Mathf.Min(_dist, dHard);
            dist = _dist;
            pos = targetPivot + (desired - targetPivot).normalized * dist;

            // Lùi sát tường nhà/vách: camera bị kéo lại gần thì nâng lên cao và chúc xuống nhìn nhân vật,
            // thay vì dí sát gáy (đầu nhân vật che kín màn hình). Độ nâng làm mượt để không giật.
            float shortfall = Mathf.Clamp01(1f - (pos - targetPivot).magnitude / Mathf.Max(0.01f, config.cameraDistance));
            float wantRise = shortfall > 0.08f ? shortfall * MaxRise : 0f;
            _rise = Mathf.Lerp(_rise, wantRise, 1f - Mathf.Exp(-RiseSharpness * dt));
            float rise = _rise;
            if (rise > 0.01f && Physics.SphereCast(pos, radius, Vector3.up, out RaycastHit roof, rise, mask | LayerMask.GetMask(GameLayers.CameraBlock), QueryTriggerInteraction.Ignore))
                rise = Mathf.Max(0f, roof.distance - 0.05f);   // mái hiên phía trên: nâng tới sát mái thôi
            if (rise > 0.01f)
            {
                pos += Vector3.up * rise;
                Vector3 flat = Vector3.ProjectOnPlane(targetPivot - pos, Vector3.up);
                float look = Mathf.Atan2(pos.y - targetPivot.y, Mathf.Max(0.05f, flat.magnitude)) * Mathf.Rad2Deg;
                rot = Quaternion.Euler(Mathf.Clamp(look, _pitch, MaxRisePitch), _yaw, 0f);
            }
        }

        const float MaxRise = 1.6f, RiseSharpness = 8f, MaxRisePitch = 45f;
        const float PullInSharpness = 9f, PushOutSharpness = 3.5f;
        float _rise, _dist;

        /// <summary>Vách ranh giới bản đồ (gốc "Boundary") hoặc khối rất lớn: camera không được vượt qua.</summary>
        public static bool IsBoundaryBlocker(Collider c)
        {
            if (c.transform.root.name == "Boundary") return true;
            var size = c.bounds.size;
            return size.y > 2.4f && Mathf.Max(size.x, size.z) >= 14f && Mathf.Max(size.x, size.z) < 60f;
        }

        static readonly System.Func<Collider, bool> AnyCollider = _ => true;
        static readonly System.Func<Collider, bool> Boundary = IsBoundaryBlocker;
        static readonly RaycastHit[] Hits = new RaycastHit[48];   // dùng lại, không cấp phát mỗi khung hình

        /// <summary>Như bản dưới, nhưng bỏ qua collider không qua được bộ lọc.</summary>
        public static Vector3 ResolveCameraPosition(Vector3 pivot, Vector3 desired, float radius, int mask, System.Func<Collider, bool> blocks)
        {
            Vector3 delta = desired - pivot;
            float distance = delta.magnitude;
            if (distance < 0.001f) return pivot;
            Vector3 direction = delta / distance;
            float limit = distance;
            int count = Physics.SphereCastNonAlloc(pivot, radius, direction, Hits, distance, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (!blocks(hit.collider)) continue;
                float d = hit.distance;
                if (d <= 0f)
                {
                    // Vật đã chạm sẵn điểm đầu (đứng sát tường): chỉ tính khi camera thật sự lùi vào nó, không thì bỏ qua.
                    if (!hit.collider.Raycast(new Ray(pivot, direction), out var rh, distance)) continue;
                    d = rh.distance - radius;
                }
                limit = Mathf.Min(limit, Mathf.Max(0f, d - 0.02f));
            }
            return pivot + direction * Mathf.Max(limit, Mathf.Min(distance, 0.6f));
        }

        float CollisionRadius(float fov)
        {
            float near = cam != null ? cam.nearClipPlane : 0.1f;
            float halfHeight = near * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * (cam != null ? cam.aspect : 1f);
            return Mathf.Max(config.cameraCollisionRadius, Mathf.Sqrt(near * near + halfHeight * halfHeight + halfWidth * halfWidth));
        }

        /// <summary>Không ép khoảng cách tối thiểu khi vật cản nằm gần hơn giới hạn đó.</summary>
        public static Vector3 ResolveCameraPosition(Vector3 pivot, Vector3 desired, float radius, int mask)
        {
            // Đứng dưới đá/mái nhô: tâm xoay ngang đầu chạm hình học thì hạ xuống để camera không nằm trong vật.
            if (Physics.CheckSphere(pivot, 0.1f, mask, QueryTriggerInteraction.Ignore)) pivot.y -= 0.25f;
            Vector3 delta = desired - pivot;
            float distance = delta.magnitude;
            if (distance < 0.001f) return pivot;
            Vector3 direction = delta / distance;
            // SphereCast bỏ qua collider đang overlap với điểm xuất phát; tia tâm bổ sung giới hạn.
            if (Physics.Raycast(pivot, direction, out RaycastHit centerHit, distance, mask, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0f, centerHit.distance - radius - 0.02f);
            if (distance > 0f && Physics.SphereCast(pivot, radius, direction, out RaycastHit hit, distance, mask, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0f, hit.distance - 0.02f);
            for (int i = 0; i < 16 && distance > 0f; i++)
            {
                Vector3 candidate = pivot + direction * distance;
                if (!Physics.CheckSphere(candidate, radius, mask, QueryTriggerInteraction.Ignore)) return candidate;
                distance = Mathf.Max(0f, distance - Mathf.Max(radius * 0.5f, 0.025f));
            }
            return pivot;
        }
    }
}
