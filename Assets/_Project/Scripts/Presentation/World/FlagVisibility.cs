using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.World
{
    /// <summary>Chỉ hiện các vật trong danh sách khi cờ đã bật (đồ trong kho còn khóa). Dẫn xuất từ cờ nên Continue/Load tự đúng.</summary>
    public sealed class FlagVisibility : MonoBehaviour
    {
        [SerializeField] FlagId flag;
        [SerializeField] GameObject[] targets = new GameObject[0];

        WorldState _world;

        void Start()
        {
            if (GameContext.Services == null || !GameContext.Services.TryGet(out _world)) return;
            Apply();
            _world.Changed += OnFlag;
        }

        void OnDestroy() { if (_world != null) _world.Changed -= OnFlag; }

        void OnFlag(FlagId f, bool v) { if (f == flag) Apply(); }

        void Apply()
        {
            bool on = _world.IsSet(flag);
            foreach (var t in targets) if (t != null) t.SetActive(on);
        }
    }
}
