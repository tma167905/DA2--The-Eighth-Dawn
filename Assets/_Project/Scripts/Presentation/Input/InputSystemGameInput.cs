using SevenDays.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Input
{
    /// <summary>
    /// Cài đặt IGameInput bằng Input System. Gán asset SevenDaysInput.inputactions trong Inspector.
    /// Lọc theo InputContext (khóa Move/Look/Interact ngoài Exploration).
    /// </summary>
    public sealed class InputSystemGameInput : MonoBehaviour, IGameInput
    {
        const string MapName = "Gameplay";

        [SerializeField] InputActionAsset actionsAsset;
        [SerializeField] InputContext startContext = InputContext.Exploration;

        InputActionMap _map;
        InputAction _move, _look, _point, _interact, _inventory, _watch, _cancel, _primary, _secondary;

        public InputContext Context { get; set; }

        bool Exploring => Context == InputContext.Exploration;
        bool NotBlocked => Context != InputContext.Blocked;

        public Vector2 Move => Exploring ? Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f) : Vector2.zero;
        /// <summary>
        /// Bấm C khi đang đi lại: thả con trỏ để bấm nút trên màn hình, góc nhìn đứng yên. Bấm lại, bước đi hoặc mở bảng khác thì khóa lại.
        /// Không dùng Alt: Windows và Unity Editor giữ phím đó cho thanh menu nên game lúc nhận lúc không.
        /// </summary>
        public static bool FreePointer { get; private set; }

        void Update()
        {
            var kb = Keyboard.current;
            if (!Exploring || kb == null) { FreePointer = false; return; }
            if (kb.cKey.wasPressedThisFrame) FreePointer = !FreePointer;
            else if (FreePointer && Move.sqrMagnitude > 0.01f) FreePointer = false;
        }

        public Vector2 Look => Exploring && !FreePointer ? _look.ReadValue<Vector2>() : Vector2.zero;
        public Vector2 Pointer => NotBlocked ? _point.ReadValue<Vector2>() : Vector2.zero;

        public bool InteractPressed => Exploring && _interact.WasPressedThisFrame();
        public bool InventoryPressed => NotBlocked && _inventory.WasPressedThisFrame();
        public bool WatchPressed => NotBlocked && _watch.WasPressedThisFrame();
        public bool CancelPressed => NotBlocked && _cancel.WasPressedThisFrame();
        public bool PrimaryPressed => NotBlocked && _primary.WasPressedThisFrame();
        public bool PrimaryHeld => NotBlocked && _primary.IsPressed();
        public bool PrimaryReleased => NotBlocked && _primary.WasReleasedThisFrame();
        public bool SecondaryPressed => NotBlocked && _secondary.WasPressedThisFrame();

        void Awake()
        {
            Context = startContext;
            if (actionsAsset == null)
            {
                Debug.LogError("[InputSystemGameInput] Chưa gán InputActionAsset (SevenDaysInput).", this);
                enabled = false;
                return;
            }
            // Bản sao riêng để không chia sẻ trạng thái bật/tắt giữa các instance.
            actionsAsset = Instantiate(actionsAsset);
            _map = actionsAsset.FindActionMap(MapName, true);
            _move = _map.FindAction("Move", true);
            _look = _map.FindAction("Look", true);
            _point = _map.FindAction("Point", true);
            _interact = _map.FindAction("Interact", true);
            _inventory = _map.FindAction("Inventory", true);
            _watch = _map.FindAction("Watch", true);
            _cancel = _map.FindAction("Cancel", true);
            _primary = _map.FindAction("Primary", true);
            _secondary = _map.FindAction("Secondary", true);
        }

        void OnEnable()
        {
            _map?.Enable();
            _typing = Keyboard.current;
            if (_typing != null) _typing.onTextInput += OnText;
        }

        void OnDisable()
        {
            _map?.Disable();
            FreePointer = false;
            if (_typing != null) _typing.onTextInput -= OnText;
            _typing = null;
        }

        Keyboard _typing;
        float _nextTypingNotice;

        // Bộ gõ tiếng Việt (UniKey…) đổi phím W thành "ư" trước khi game nhận được, nên nhân vật đứng yên. Thấy chữ có dấu thì báo cách xử lý.
        void OnText(char c)
        {
            if (c < 0x80 || !char.IsLetter(c) || !Exploring || Time.unscaledTime < _nextTypingNotice) return;
            if (GameContext.Services == null || !GameContext.Services.TryGet(out ToastState toast)) return;
            _nextTypingNotice = Time.unscaledTime + 30f;
            toast.Text = "Bộ gõ tiếng Việt đang chặn phím di chuyển. Hãy chuyển bộ gõ sang tiếng Anh, hoặc đi bằng các phím mũi tên.";
            toast.Until = Time.unscaledTime + 8f;
        }
    }
}
