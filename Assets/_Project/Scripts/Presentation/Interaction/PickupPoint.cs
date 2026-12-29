using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Điểm nhặt. Nhặt → đặt cờ "Picked_&lt;pointId&gt;" (không nhặt lại sau Load) và phát <see cref="PickupCollected"/>
    /// (Inventory lắng nghe, S6.1). Có thể cấu hình lúc chạy (<see cref="Configure"/>) bởi PlacementResolver (S6.2).
    /// <c>nightOnly</c>: chỉ hiện/nhặt được ban đêm (AUX01). Thêm cho GDD v3.4 §3.3: khóa theo cờ (kho, bãi đá sau R04),
    /// phải tự quét trước khi lấy (bãi phế liệu, cờ "Scanned_&lt;id&gt;"), và đánh thức mẫu đá ban ngày (đếm bằng giờ game, không lưu).
    /// </summary>
    public sealed class PickupPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] string pointId = "";
        [SerializeField] ItemId item;
        [SerializeField] int amount = 1;
        [SerializeField] string prompt = "E — Nhặt";
        [SerializeField] GameObject visual;
        [SerializeField] Renderer visualRenderer;
        [SerializeField] bool nightOnly;
        [SerializeField] string variant = "";
        [SerializeField] string requireFlag = "";
        [SerializeField] string lockedReason = "";
        [SerializeField] int strength;
        [SerializeField] float wakeSeconds;

        WorldState _world;
        EventBus _bus;
        TimeManager _time;
        ScanLog _scan;
        ToastState _feedback;
        DefinitionRegistry<ItemDefinition> _items;
        bool _shown = true;
        float _wakeAt = -1f;   // giây đồng hồ game lúc mẫu thức dậy; -1 = chưa đánh thức
        string _name = "";
        FlagId PickedFlag => new FlagId("Picked_" + pointId);
        FlagId ScannedFlag => new FlagId("Scanned_" + pointId);
        FlagId RejectedFlag => new FlagId("Rejected_" + pointId);   // đã thử lấy mẫu phế liệu không đạt

        public string PointId => pointId;
        public Vector3 FocusPoint => transform.position;
        public bool IsPicked => _world != null && _world.IsSet(PickedFlag);
        public string Variant => variant;
        /// <summary>Đang có ở đó và còn đáng tới (mẫu phế liệu đã thử mà không dùng được thì thôi): đích cho mũi tên chỉ đường.</summary>
        public bool WorthVisiting => ShouldShow() && !Rejected;
        /// <summary>Lấy được về túi (phế liệu ngoài khoảng độ cứng thì chỉ quét được, không lấy được).</summary>
        public bool Takeable => strength <= 0 || AlloyTest.Passes(strength);

        public string Prompt
        {
            get
            {
                if (strength > 0 && !Scanned) return "E — Quét mẫu phế liệu";
                if (Rejected) return $"Độ cứng {strength}: {AlloyTest.Problem(strength)}";
                if (strength > 0) return $"{prompt} (độ cứng {strength})";   // không báo đạt hay chưa: người chơi tự so với sổ tay
                if (Waking) return $"Đang đánh thức mẫu… {Mathf.CeilToInt(_wakeAt - _time.ActiveSeconds)} s";
                if (NeedsWake) return "E — Đánh thức mẫu đá" + (string.IsNullOrEmpty(variant) ? "" : " " + variant);
                return prompt;
            }
        }

        public void Configure(string id, ItemId itemId, int count, bool night, Renderer renderer)
        {
            pointId = id; item = itemId; amount = count; nightOnly = night; visualRenderer = renderer;
            RefreshPrompt();
            Refresh();
        }

        /// <summary>Cấu hình thêm từ catalog (GDD v3.4 §3.3).</summary>
        public void ConfigureRules(string itemVariant, string flag, string reason, int sampleStrength, float wake)
        {
            variant = itemVariant ?? ""; requireFlag = flag ?? ""; lockedReason = reason ?? ""; strength = sampleStrength; wakeSeconds = wake;
            RefreshPrompt();
        }

        /// <summary>Gán hình hiển thị thật (ART-S5); thay cho renderer bi vàng placeholder.</summary>
        public void SetVisual(GameObject v) { visual = v; Refresh(); }

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _world); s.TryGet(out _bus); s.TryGet(out _time); s.TryGet(out _items); s.TryGet(out _scan); s.TryGet(out _feedback);
            if (string.IsNullOrEmpty(pointId)) Debug.LogError("[PickupPoint] Thiếu pointId.", this);
            RefreshPrompt();
            Refresh();
        }

        void Update()
        {
            // Hiện/ẩn theo ban đêm & cờ nhặt (dẫn xuất, tính lại mỗi khung — rẻ).
            bool show = ShouldShow();
            if (show != _shown) Refresh();
        }

        // Đồ trong kho chưa mở thì chưa thấy được (GDD v3.4 §3.3).
        bool InLockedShed => requireFlag == VillageFlags.ShedOpened.Value && !_world.IsSet(VillageFlags.ShedOpened);
        bool ShouldShow() => _world != null && !IsPicked && !InLockedShed && (!nightOnly || (_time != null && NpcSchedule.IsNightPoint(_time.Phase)));
        bool Scanned => _world != null && _world.IsSet(ScannedFlag);
        bool Rejected => _world != null && _world.IsSet(RejectedFlag);
        bool IsNight => _time != null && NpcSchedule.IsNightPoint(_time.Phase);
        bool NeedsWake => wakeSeconds > 0f && !IsNight && _time != null && (_wakeAt < 0f || _time.ActiveSeconds < _wakeAt);
        bool Waking => NeedsWake && _wakeAt >= 0f;

        void RefreshPrompt()
        {
            _name = _items != null && _items.TryGet(item.Value, out var d) ? d.DisplayName : item.Value;
            prompt = "E — Nhặt " + _name + (string.IsNullOrEmpty(variant) ? "" : " (mẫu " + variant + ")");
        }

        void Refresh()
        {
            _shown = ShouldShow();
            if (visual != null) visual.SetActive(_shown);
            if (visualRenderer != null) visualRenderer.enabled = _shown;
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = _shown;
            if (!_shown) _wakeAt = -1f;   // mẫu trả về bãi thì ngủ lại
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (!_shown) return false;
            if (!string.IsNullOrEmpty(requireFlag) && (_world == null || !_world.IsSet(new FlagId(requireFlag))))
            {
                reason = string.IsNullOrEmpty(lockedReason) ? "Chưa lấy được." : lockedReason;
                return false;
            }
            if (Waking) { reason = "Mẫu đang thức dậy, chờ chút."; return false; }
            return true;
        }

        public void Interact()
        {
            if (_world == null || !CanInteract(out _)) return;
            if (strength > 0 && _world.Set(ScannedFlag))
            {
                string line = $"Mẫu phế liệu: độ cứng {strength}";
                _scan?.Add(pointId, line);
                _bus?.Publish(new ScanPerformed(pointId));
                Tell(line + ".");
                return;
            }
            if (strength > 0 && !AlloyTest.Passes(strength)) { _world.Set(RejectedFlag); Tell($"Độ cứng {strength}: {AlloyTest.Problem(strength)}. Không dùng được."); return; }
            if (NeedsWake)
            {
                _wakeAt = _time.ActiveSeconds + wakeSeconds;
                Tell($"Ban ngày đá ngủ. Giữ máy đo cạnh mẫu {wakeSeconds:0} giây cho nó sáng lên.");
                return;
            }
            if (!_world.Set(PickedFlag)) return;
            _bus?.Publish(new PickupCollected(pointId, item, amount, variant));
            Refresh();
        }

        void Tell(string text)
        {
            if (_feedback == null) return;   // kết quả quét không phải lỗi nên hiện ở dòng thông báo, không kèm tiếng báo sai
            _feedback.Text = text; _feedback.Until = Time.unscaledTime + 4f;
        }
    }
}
