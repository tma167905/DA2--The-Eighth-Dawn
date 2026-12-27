using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Chọn mục tiêu tương tác gần nhất trước mặt nhân vật và xử lý phím E (GDD §2.2).
    /// Đặt trên GameplayRoot của Player. Chỉ hoạt động ở InputContext.Exploration.
    /// </summary>
    public sealed class InteractionSensor : MonoBehaviour
    {
        [SerializeField] PlayerConfig config;
        [SerializeField] Transform origin;          // Anchors/InteractOrigin
        [SerializeField] Transform facing;          // hướng mặt (root Player)

        readonly Collider[] _buffer = new Collider[24];
        IGameInput _input;
        InteractionPromptState _prompt;
        WorldState _world;
        IInteractable _current;
        bool _ready;   // đã ở trạng thái đi lại từ khung hình trước: phím E vừa đóng màn khác không dùng lại ở đây

        public IInteractable Current => _current;

        void Start()
        {
            var services = GameContext.Services;
            if (services == null || !services.TryGet(out _input) || !services.TryGet(out _prompt))
                Debug.LogError("[InteractionSensor] Thiếu dịch vụ (GameRoot chưa chạy?).", this);
            services?.TryGet(out _world);
            if (origin == null) origin = transform;
            if (facing == null) facing = transform;
        }

        void Update()
        {
            if (_input == null || _prompt == null) return;

            if (_input.Context != InputContext.Exploration)
            {
                _current = null;
                _ready = false;
                _prompt.Clear();
                return;
            }

            bool ready = _ready;
            _ready = true;
            _current = FindBest();
            if (_current == null) { _prompt.Clear(); }
            else
            {
                bool ok = _current.CanInteract(out var reason);
                _prompt.Visible = true;
                // Phím E chỉ nhắc tới khi người chơi đã dùng loại vật đó một lần; cổng thì luôn nhắc.
                var used = FirstTimeHints.Flag("use_" + _current.GetType().Name);
                bool withKey = ok && (_current is PortalInteractable || _world == null || !_world.IsSet(used));
                _prompt.Text = PlayerText.Prompt(_current.Prompt, withKey);
                _prompt.LockedReason = ok ? string.Empty : reason;

                if (ready && _input.InteractPressed)
                {
                    if (ok) { _world?.Set(used); _current.Interact(); }
                    else
                    {
                        _prompt.Feedback = reason;
                        _prompt.FeedbackUntil = Time.unscaledTime + 2f;
                    }
                }
            }
        }

        IInteractable FindBest()
        {
            int mask = LayerMask.GetMask(GameLayers.Interactable, GameLayers.Npc);
            int n = Physics.OverlapSphereNonAlloc(origin.position, config.interactRange, _buffer, mask, QueryTriggerInteraction.Collide);
            IInteractable best = null;
            float bestDist = float.MaxValue;
            float cosLimit = Mathf.Cos(config.interactHalfAngle * Mathf.Deg2Rad);
            for (int i = 0; i < n; i++)
            {
                var it = _buffer[i].GetComponentInParent<IInteractable>();
                if (it == null) continue;
                Vector3 to = it.FocusPoint - origin.position;
                float dist = to.magnitude;
                if (dist > 0.01f)
                {
                    Vector3 flat = new Vector3(to.x, 0f, to.z);
                    Vector3 fwd = new Vector3(facing.forward.x, 0f, facing.forward.z);
                    if (flat.sqrMagnitude > 0.0001f && Vector3.Dot(flat.normalized, fwd.normalized) < cosLimit) continue;
                }
                // Nhật ký chưa đọc nằm sát quả cầu năng lượng: nhiệm vụ mở đầu cần nó nên được chọn trước.
                if (it is Story.DocumentInteractable doc && doc.IsDiary && _world != null && !_world.IsSet(StoryFlags.DiaryRead)) return it;
                if (it is Repair.RepairBay bay && bay.Repaired) dist += 1f;   // bộ phận đã sửa xong nhường lời nhắc cho thứ còn làm được ở gần đó
                if (dist < bestDist) { bestDist = dist; best = it; }
            }
            return best;
        }
    }
}
