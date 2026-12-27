using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.World
{
    /// <summary>
    /// Đặt NPC theo pha (S5.5): khi nạp map đặt đúng điểm ngày/đêm; khi pha đổi thì dịch tới điểm mới
    /// (không AI, không mô phỏng ngủ — GDD §5). Nếu NPC đang tương tác (<see cref="NpcBusyState"/>) thì đợi tới khi rảnh.
    /// Logic chỉ dùng ID + Anchor (NpcDayPoint/NpcNightPoint), không phụ thuộc mesh.
    /// </summary>
    public sealed class NpcPlacement : MonoBehaviour
    {
        [SerializeField] string npcId = "";
        [SerializeField] float heightOffset = 0.5f;

        TimeManager _time;
        NpcBusyState _busy;
        System.IDisposable _sub;
        Transform _day, _night;
        bool _atNight, _placed;

        public string NpcId => npcId;
        public bool IsAtNightPoint => _atNight;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _time); s.TryGet(out _busy);
            var scene = gameObject.scene;
            var d = AnchorQuery.FindFirst(scene, AnchorKind.NpcDayPoint, npcId);
            var n = AnchorQuery.FindFirst(scene, AnchorKind.NpcNightPoint, npcId);
            _day = d != null ? d.transform : null;
            _night = n != null ? n.transform : null;
            Place(_time != null && NpcSchedule.IsNightPoint(_time.Phase));
        }

        void Update()
        {
            if (_time == null) return;
            bool wantNight = NpcSchedule.IsNightPoint(_time.Phase);
            if (_placed && wantNight == _atNight) return;
            if (_busy != null && _busy.IsBusy(npcId)) return;   // đổi điểm sau khi đóng thoại
            Place(wantNight);
        }

        void Place(bool night)
        {
            var target = night ? _night : _day;
            if (target != null)
            {
                var p = target.position;
                if (WorldStandingPosition.TryFind(p, 4f, out var feet))
                    transform.position = feet + Vector3.up * heightOffset;
                else transform.position = new Vector3(p.x, heightOffset, p.z);
            }
            _atNight = night;
            _placed = true;
        }
    }
}
