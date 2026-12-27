using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.Player
{
    /// <summary>
    /// Di chuyển nhân vật (GDD §2.2): WASD đi tới/lùi/sang trái/sang phải theo hướng nhìn, chuột ngang xoay góc nhìn 360 độ; camera bám sau lưng. CharacterController, trọng lực.
    /// Script đặt trên GameplayRoot; CharacterController nằm ở root prefab (nó phải di chuyển root).
    /// Không phụ thuộc mesh: VisualRoot chỉ để hiển thị/ẩn.
    /// </summary>
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] CharacterController body;
        [SerializeField] PlayerConfig config;
        [SerializeField] Transform cameraTransform;
        [SerializeField] GameObject visualRoot;

        IGameInput _input;
        Animator _casper;
        static readonly int CasperSpeed = Animator.StringToHash("CasperSpeed");
        Vector3 _horizontalVelocity;
        float _verticalVelocity;
        Vector3 _lastSafePosition;
        Quaternion _lastSafeRotation;
        bool _hasSafePosition;

        public bool ControlEnabled { get; set; } = true;
        public Transform BodyTransform => body.transform;

        SettingsState _settings;   // độ nhạy chuột do người chơi chọn

        void Start()
        {
            if (body != null) RememberSafePosition();
            if (visualRoot != null)
            {
                var model = visualRoot.transform.Find("CHAR_Casper");
                if (model != null) _casper = model.GetComponent<Animator>();
            }
            var services = GameContext.Services;
            if (services == null || !services.TryGet(out _input))
                Debug.LogError("[PlayerController] Thiếu IGameInput (GameRoot chưa chạy?).", this);
            services?.TryGet(out _settings);
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        void Update()
        {
            if (_input == null || body == null || !body.enabled) return;
            float dt = Time.deltaTime;

            // Camera luôn ở sau lưng: chỉ chuột xoay hướng nhìn, WASD đi theo hướng nhìn đó.
            Vector2 move = ControlEnabled ? _input.Move : Vector2.zero;
            float turn = ControlEnabled ? _input.Look.x * config.lookSensitivity * (_settings != null ? _settings.Sensitivity / 100f : 1f) : 0f;
            if (Mathf.Abs(turn) > 0.0001f) body.transform.Rotate(0f, turn, 0f, Space.World);
            Vector3 wish = body.transform.rotation * LocalWish(move) * config.walkSpeed;
            TurnVisual(move, dt);
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wish, config.acceleration * dt);

            if (body.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += config.gravity * dt;

            body.Move((_horizontalVelocity + Vector3.up * _verticalVelocity) * dt);
            if (body.isGrounded && body.transform.position.y >= -0.25f) RememberSafePosition();
            // Bảo hiểm nếu lọt qua hình học: trở về điểm đứng hợp lệ gần nhất trong map hiện tại.
            if (body.transform.position.y < -3f && _hasSafePosition)
            {
                Teleport(_lastSafePosition + Vector3.up * 0.1f, _lastSafeRotation);
                if (cameraTransform != null && cameraTransform.TryGetComponent(out SevenDays.Presentation.CameraSystem.CameraDirector director))
                    director.SnapBehindPlayer(director.Yaw);
                return;
            }
            if (_casper != null && _casper.isActiveAndEnabled && dt > 0f)
            {
                var v = body.velocity;
                _casper.SetFloat(CasperSpeed, new Vector2(v.x, v.z).magnitude, 0.075f, dt);
            }

        }

        /// <summary>Hướng đi trong hệ của người chơi (x = phải, z = tới).</summary>
        public static Vector3 LocalWish(Vector2 move) => new Vector3(move.x, 0f, move.y);

        /// <summary>Góc xoay riêng của mô hình so với hướng nhìn: luôn quay mặt theo hướng đang đi (S thì quay mặt lại camera).</summary>
        public static float VisualYaw(Vector2 move)
            => move.sqrMagnitude < 0.01f ? 0f : Mathf.Atan2(move.x, move.y) * Mathf.Rad2Deg;

        float _visualYaw;
        void TurnVisual(Vector2 move, float dt)
        {
            if (visualRoot == null) return;
            // Vừa dừng bước thì giữ nguyên hướng mặt; đang thoại/sửa máy (mất điều khiển) thì quay về hướng nhìn.
            bool idle = ControlEnabled && move.sqrMagnitude < 0.01f;
            if (!idle) _visualYaw = Mathf.LerpAngle(_visualYaw, VisualYaw(move), 1f - Mathf.Exp(-config.turnSharpness * dt));
            visualRoot.transform.localRotation = Quaternion.Euler(0f, _visualYaw, 0f);
        }

        public void SetVisible(bool visible)
        {
            if (visualRoot != null) visualRoot.SetActive(visible);
        }

        /// <summary>Đặt vị trí/hướng (spawn, qua cổng). Tắt CharacterController tạm thời để không bị đẩy.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = body.enabled;
            body.enabled = false;
            body.transform.SetPositionAndRotation(position, rotation);
            body.enabled = wasEnabled;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _visualYaw = 0f;
            RememberSafePosition(); // không mang vị trí an toàn của map cũ qua cổng.
            if (_casper != null && _casper.isActiveAndEnabled) _casper.SetFloat(CasperSpeed, 0f);
        }

        void RememberSafePosition()
        {
            _lastSafePosition = body.transform.position;
            _lastSafeRotation = body.transform.rotation;
            _hasSafePosition = true;
        }
    }
}
