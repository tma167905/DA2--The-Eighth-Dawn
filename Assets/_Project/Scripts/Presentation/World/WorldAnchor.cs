using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.World
{
    /// <summary>
    /// Đánh dấu một Anchor trong scene. Id theo mã GDD (M01, NPC01, MAT03…) hoặc nhóm do hệ thống quy định.
    /// Đặt dưới nhánh "Anchors" của prefab/scene; layer Anchor. Vẽ gizmo trong Editor để dễ đặt.
    /// </summary>
    public sealed class WorldAnchor : MonoBehaviour
    {
        [SerializeField] AnchorKind kind;
        [SerializeField] string id = "";
        [SerializeField] string group = "";   // vd. vật phẩm: các PickupCandidate cùng group là ứng viên của một vật

        public AnchorKind Kind => kind;
        public string Id => id;
        public string Group => group;

        /// <summary>Tên chuẩn: Kind_Id (hoặc Kind nếu Id rỗng).</summary>
        public string ExpectedName => string.IsNullOrEmpty(id) ? kind.ToString() : $"{kind}_{id}";

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.color = ColorOf(kind);
            Gizmos.DrawWireSphere(transform.position, 0.25f);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.6f);
            UnityEditor.Handles.Label(transform.position + Vector3.up * 0.35f, name);
        }

        static Color ColorOf(AnchorKind k)
        {
            switch (k)
            {
                case AnchorKind.Spawn: return Color.green;
                case AnchorKind.CameraAnchor: return Color.cyan;
                case AnchorKind.SnapPoint: return Color.yellow;
                case AnchorKind.NpcDayPoint: return new Color(1f, 0.8f, 0.2f);
                case AnchorKind.NpcNightPoint: return new Color(0.4f, 0.4f, 1f);
                case AnchorKind.PickupCandidate: return new Color(1f, 0.5f, 0f);
                case AnchorKind.Waypoint: return Color.white;
                default: return Color.magenta;
            }
        }
#endif
    }
}
