using System.Collections.Generic;
using SevenDays.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SevenDays.Presentation.World
{
    /// <summary>Tra Anchor trong một scene theo (Kind, Id/Group). Dùng khi khởi tạo (không gọi mỗi frame).</summary>
    public static class AnchorQuery
    {
        public static List<WorldAnchor> Find(Scene scene, AnchorKind kind, string idOrNull = null, string groupOrNull = null)
        {
            var result = new List<WorldAnchor>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var a in root.GetComponentsInChildren<WorldAnchor>(true))
                {
                    if (a.Kind != kind) continue;
                    if (idOrNull != null && a.Id != idOrNull) continue;
                    if (groupOrNull != null && a.Group != groupOrNull) continue;
                    result.Add(a);
                }
            return result;
        }

        public static WorldAnchor FindFirst(Scene scene, AnchorKind kind, string id)
        {
            var list = Find(scene, kind, id);
            return list.Count > 0 ? list[0] : null;
        }
    }
}
