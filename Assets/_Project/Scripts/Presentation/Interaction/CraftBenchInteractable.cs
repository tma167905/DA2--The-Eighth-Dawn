using System.Text;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Bàn gia công (GDD v3.4 §5.7): E → chọn công thức bằng phím số, Esc đóng. Lúc chọn đồng hồ dừng; làm xong thì đồng hồ game
    /// tiến thêm đúng thời gian gia công, người chơi không phải đứng chờ.
    /// </summary>
    public sealed class CraftBenchInteractable : MonoBehaviour, IInteractable
    {
        GameStateStack _state; WorldState _world; Inventory _inventory; TimeManager _time; CraftMenuState _ui; ToastState _toast; StoryCatalog _story; EventBus _bus;
        bool _open;

        public string Prompt => "E — Gia công";
        public Vector3 FocusPoint => transform.position;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _state); s.TryGet(out _world); s.TryGet(out _inventory); s.TryGet(out _time); s.TryGet(out _ui); s.TryGet(out _toast); s.TryGet(out _story); s.TryGet(out _bus);
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (_ui == null || _inventory == null || _time == null) { reason = "Bàn gia công chưa sẵn sàng."; return false; }
            if (!_time.IsRunningPhase) { reason = "Cần làm xong nhiệm vụ 1 trước."; return false; }
            return true;
        }

        public void Interact()
        {
            if (_open || !CanInteract(out _)) return;
            _state.Push(GameState.Reading);
            _open = true;
            Refresh();
        }

        void Refresh()
        {
            var sb = new StringBuilder("BÀN GIA CÔNG  (phím số chọn · Esc đóng)\n\n");
            for (int i = 0; i < CraftRules.All.Count; i++)
            {
                var r = CraftRules.All[i];
                sb.AppendLine($"{i + 1}. {r.Name}: {r.Amount} hợp kim thô, {r.Seconds:0} giây" + (!CraftRules.IsNeeded(_inventory, _world, r) ? "  (đã có)" : CraftRules.HasMaterial(_inventory, _world, r) ? "" : "  (thiếu hợp kim)"));
            }
            _ui.Body = sb.ToString();
            _ui.Visible = true;
        }

        void Update()
        {
            if (!_open) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
            for (int i = 0; i < CraftRules.All.Count && i < keys.Length; i++)
            {
                if (!kb[keys[i]].wasPressedThisFrame) continue;
                var r = CraftRules.All[i];
                int spoiled = CraftRules.TrySpoil(_inventory, _world, r);
                if (spoiled >= 0)
                {
                    Close();
                    bool brittle = AlloyTest.TooBrittle(AlloyTest.Samples[spoiled].Strength);
                    _bus?.Publish(new RepairFeedback("", "", RepairSoundAction.Error));
                    _toast.Text = _story != null ? _story.Line(brittle ? StoryIds.Q01Cracked : StoryIds.Q01Bent) : string.Empty; _toast.Until = Time.unscaledTime + 7f;
                    _time.Tick(CraftRules.StandardSeconds, true);
                    return;
                }
                if (!CraftRules.TryCraft(_inventory, _world, r)) return;   // bảng đã ghi lý do
                Close();
                _toast.Text = $"Đã gia công: {r.Name}."; _toast.Until = Time.unscaledTime + 4f;
                _time.Tick(r.Seconds, true);
                return;
            }
        }

        void Close()
        {
            _open = false;
            _ui.Visible = false;
            _state.Remove(GameState.Reading);
        }

        void OnDisable() { if (_open && _state != null) Close(); }
    }
}
