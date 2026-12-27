using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.World
{
    /// <summary>Tìm mặt sàn và thể tích đứng trống gần anchor, không thay ID, seed hay anchor gốc.</summary>
    public static class WorldStandingPosition
    {
        public static bool TryFind(Vector3 requested, float maxRadius, out Vector3 feet)
        {
            int mask = LayerMask.GetMask(GameLayers.WorldGeometry, "Default");
            Physics.SyncTransforms();
            if (TryAt(requested, mask, out feet)) return true;
            // Thứ tự nhất quán; không tiêu thụ RNG gameplay. Ưu tiên đúng vị trí hoặc gần nhất.
            for (float radius = 0.5f; radius <= maxRadius + 0.01f; radius += 0.5f)
            {
                int steps = Mathf.Max(8, Mathf.CeilToInt(radius * 2f * Mathf.PI / 0.4f));
                for (int i = 0; i < steps; i++)
                {
                    float angle = i * 2f * Mathf.PI / steps;
                    var p = requested + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                    if (TryAt(p, mask, out feet)) return true;
                }
            }
            feet = requested;
            return false;
        }

        static bool TryAt(Vector3 requested, int mask, out Vector3 feet)
        {
            // Các map hiện tại có nền y=0; giới hạn độ cao bước chân để không đặt đồ trên mái/bệ cao không có lối lên.
            var origin = new Vector3(requested.x, Mathf.Max(requested.y + 0.8f, 1.2f), requested.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit h, origin.y + 0.15f, mask, QueryTriggerInteraction.Ignore)
                && h.point.y >= -0.1f && h.point.y <= 0.35f && h.normal.y >= 0.65f)
            {
                const float r = 0.25f;
                feet = h.point + Vector3.up * 0.04f;
                var bottom = feet + Vector3.up * r;
                var top = feet + Vector3.up * (1f - r);
                if (!Physics.CheckCapsule(bottom, top, r, mask, QueryTriggerInteraction.Ignore)) return true;
            }
            feet = requested;
            return false;
        }
    }
}
