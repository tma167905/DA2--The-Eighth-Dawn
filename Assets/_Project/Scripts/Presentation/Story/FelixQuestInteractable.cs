using System.Text;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Hai nhiệm vụ ở xưởng Felix (GDD v3.4 §3.3, §8.2). Q01 bàn mẫu: phím số quét một tấm, bấm lại để lấy; tấm có độ cứng 70–90 mới đúng,
    /// tấm sai thì Felix vẫn cho mang về và nó hỏng ở bàn gia công (<see cref="AlloyTrial"/>).
    /// Q02 hộp điều khiển: phím 1, 2 vặn núm A, B; Enter bật hộp. Đúng thì bật cờ nhiệm vụ, <see cref="GiftBinder"/> trao đồ.
    /// Lúc xem đồng hồ dừng (Reading). Chọn sai chỉ mất công đi đổi. Luật ở <see cref="AlloyTest"/> và <see cref="SwitchBox"/>.
    /// </summary>
    public sealed class FelixQuestInteractable : MonoBehaviour, IInteractable
    {
        public enum Kind { SampleTable, SwitchBox }

        [SerializeField] Kind kind;

        GameStateStack _state; WorldState _world; CraftMenuState _ui; ToastState _toast; ScanLog _scan; StoryCatalog _story;
        readonly bool[] _scanned = new bool[3];
        int _a, _b;
        string _note = "";
        bool _open;

        FlagId DoneFlag => kind == Kind.SampleTable ? VillageFlags.Q01Done : VillageFlags.Q02Done;
        public bool IsSampleTable => kind == Kind.SampleTable;
        public string Prompt => kind == Kind.SampleTable ? "E — Xem bàn mẫu của Felix" : "E — Sửa hộp điều khiển của Felix";
        public Vector3 FocusPoint => transform.position;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _state); s.TryGet(out _world); s.TryGet(out _ui); s.TryGet(out _toast); s.TryGet(out _scan); s.TryGet(out _story);
            AddNamePlate();
        }

        [SerializeField, Tooltip("Độ cao bảng tên so với tâm vật; chỉnh lại khi thay hình thật.")] float labelHeight = 1f;

        /// <summary>Bảng tên nổi trên đầu để phân biệt hai đồ vật cạnh nhau.</summary>
        void AddNamePlate()
        {
            var go = new GameObject("NamePlate");
            go.transform.SetParent(transform, false);
            go.transform.position = transform.position + Vector3.up * labelHeight;
            go.AddComponent<TextMesh>().text = kind == Kind.SampleTable ? "Bàn mẫu kim loại" : "Hộp điều khiển";   // trước WorldLabel: nó đọc chữ lúc Awake
            go.AddComponent<WorldLabel>();
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (_state == null || _world == null || _ui == null) { reason = "Chưa sẵn sàng."; return false; }
            if (_world.IsSet(DoneFlag)) { reason = kind == Kind.SampleTable ? "Đã lấy tấm hợp kim." : "Hộp đã chạy."; return false; }
            return true;
        }

        public void Interact()
        {
            if (_open || !CanInteract(out _)) return;
            _note = Line(kind == Kind.SwitchBox ? StoryIds.Q02Hint
                : AlloyTrial.IsRuined(_world, 0) ? StoryIds.Q01Wrong : AlloyTrial.NeedsSwap(_world) ? StoryIds.Q01Soft : StoryIds.Q01Hint);
            _open = true;
            _ui.Title = kind == Kind.SampleTable ? "BÀN MẪU CỦA FELIX" : "HỘP ĐIỀU KHIỂN CỦA FELIX";
            _ui.Visible = true;
            _state.Push(GameState.Reading);
            Render();
        }

        void Update()
        {
            if (!_open) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (kind == Kind.SampleTable) TickTable(kb); else TickBox(kb);
        }

        void TickTable(Keyboard kb)
        {
            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3 };
            for (int i = 0; i < keys.Length; i++)
            {
                if (!kb[keys[i]].wasPressedThisFrame) continue;
                var sample = AlloyTest.Samples[i];
                if (AlloyTrial.IsRuined(_world, i)) _note = $"{sample.Name} hỏng mất rồi, chọn tấm khác.";
                else if (!_scanned[i])
                {
                    _scanned[i] = true;
                    _scan?.Add("Q01_" + i, $"{sample.Name}: độ cứng {sample.Strength}");
                    _note = $"Đã quét {sample.Name.ToLowerInvariant()}: độ cứng {sample.Strength}.";
                }
                else if (AlloyTrial.Carried(_world) == i) _note = "Cậu đang cầm tấm này rồi.";
                else
                {
                    // Không báo đúng sai ở đây: tấm sai chỉ lộ ra khi gia công.
                    AlloyTrial.Take(_world, i);
                    Close();
                    Toast(sample.Passes ? StoryIds.Q01Right : AlloyTest.TooBrittle(sample.Strength) ? StoryIds.Q01TakeShiny : StoryIds.Q01TakeSoft);
                    return;
                }
                Render();
                return;
            }
        }

        void TickBox(Keyboard kb)
        {
            if (kb.digit1Key.wasPressedThisFrame) { _a = (_a + 1) % (SwitchBox.Max + 1); Render(); }
            else if (kb.digit2Key.wasPressedThisFrame) { _b = (_b + 1) % (SwitchBox.Max + 1); Render(); }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                if (!SwitchBox.Solved(_a, _b)) { _note = "Hộp kêu rè rè rồi tắt. Thử lại."; Render(); return; }
                _world.Set(VillageFlags.Q02Done);
                Close();
                Toast(StoryIds.Q02Done);
            }
        }

        void Render()
        {
            var sb = new StringBuilder();
            if (kind == Kind.SampleTable)
            {
                for (int i = 0; i < AlloyTest.Samples.Length; i++)
                {
                    bool ruined = AlloyTrial.IsRuined(_world, i);
                    sb.AppendLine($"[{i + 1}] {AlloyTest.Samples[i].Name}   độ cứng: {(_scanned[i] || ruined ? AlloyTest.Samples[i].Strength.ToString() : "chưa quét")}{(ruined ? "   (đã hỏng)" : AlloyTrial.Carried(_world) == i ? "   (đang cầm)" : "")}");
                }
                sb.AppendLine("\nPhím số: quét tấm đó; bấm lần nữa để lấy");
            }
            else
            {
                sb.AppendLine("Trên nắp ghi: \"Hai núm cộng lại là 5. Núm B hơn núm A một nấc.\"\n");
                sb.AppendLine($"Núm A: {_a}      Núm B: {_b}      (mỗi núm 0–{SwitchBox.Max})");
                sb.AppendLine("\n[1] Vặn A · [2] Vặn B · [Enter] Bật hộp");
            }
            if (!string.IsNullOrEmpty(_note)) sb.AppendLine("\n" + _note);
            _ui.Body = sb.ToString();
        }

        string Line(string id) => _story != null ? _story.Line(id) : string.Empty;

        void Toast(string id)
        {
            if (_toast == null) return;
            _toast.Text = Line(id); _toast.Until = Time.unscaledTime + 6f;
        }

        void Close()
        {
            _open = false;
            _ui.Visible = false;
            _ui.Title = string.Empty;
            _state.Remove(GameState.Reading);
        }

        void OnDisable() { if (_open && _state != null) Close(); }
    }
}
