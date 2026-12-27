using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Đo thời gian đi từ cổng/spawn mặc định tới điểm xa nhất của map đang mở (S4.0, GDD §3.1: ≤ 45 s).
    /// Điểm đo = mọi WorldAnchor loại Waypoint, NpcDayPoint, NpcNightPoint, PickupCandidate, CameraAnchor, InteractPoint.
    /// Dùng NavMesh nếu đã bake (đường thật), ngược lại đường thẳng (cận dưới — ghi rõ trong báo cáo).
    /// Tốc độ lấy từ PlayerConfig.walkSpeed.
    /// </summary>
    public static class MapMeasureTool
    {
        public const float LimitSeconds = 45f;

        public struct Result
        {
            public string AreaScene;
            public bool UsedNavMesh;
            public int Points;
            public float MaxSeconds;
            public string FarthestName;
            public bool Pass;
        }

        [MenuItem("SevenDays/Tools/Measure Open Map Travel Time")]
        public static void MeasureMenu()
        {
            var r = Measure();
            string mode = r.UsedNavMesh ? "NavMesh" : "đường thẳng (chưa bake NavMesh — là cận dưới)";
            string msg = $"[MapMeasure] {r.AreaScene}: {r.Points} điểm, xa nhất '{r.FarthestName}' = {r.MaxSeconds:F1}s ({mode}) → {(r.Pass ? "ĐẠT" : "VƯỢT")} ngưỡng {LimitSeconds}s";
            if (r.Pass) Debug.Log(msg); else Debug.LogWarning(msg);
        }

        public static Result Measure()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var config = AssetDatabase.LoadAssetAtPath<PlayerConfig>(PlayerPrefabBuilder.ConfigPath);
            float speed = config != null ? config.walkSpeed : 4f;

            var result = new Result { AreaScene = scene.name, Pass = true, FarthestName = "-" };
            SpawnPoint start = null;
            foreach (var sp in Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
                if (sp.SpawnId == "Spawn_Default") start = sp;
            if (start == null) { Debug.LogError("[MapMeasure] Không có Spawn_Default."); result.Pass = false; return result; }

            var targets = new AnchorKind[] { AnchorKind.Waypoint, AnchorKind.NpcDayPoint, AnchorKind.NpcNightPoint, AnchorKind.PickupCandidate, AnchorKind.CameraAnchor, AnchorKind.InteractPoint };
            foreach (var a in Object.FindObjectsByType<WorldAnchor>(FindObjectsSortMode.None))
            {
                if (System.Array.IndexOf(targets, a.Kind) < 0) continue;
                result.Points++;
                float d = PathLength(start.transform.position, a.transform.position, out bool nav);
                result.UsedNavMesh |= nav;
                float t = d / speed;
                if (t > result.MaxSeconds) { result.MaxSeconds = t; result.FarthestName = a.name; }
            }
            result.Pass = result.MaxSeconds <= LimitSeconds;
            return result;
        }

        static float PathLength(Vector3 a, Vector3 b, out bool usedNav)
        {
            usedNav = false;
            var path = new NavMeshPath();
            if (NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && path.corners.Length > 1)
            {
                usedNav = true;
                float len = 0;
                for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                return len;
            }
            return Vector3.Distance(a, b);
        }
    }
}
