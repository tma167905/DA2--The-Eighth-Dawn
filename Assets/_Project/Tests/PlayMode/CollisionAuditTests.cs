#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.CameraSystem;
using SevenDays.Presentation.Interaction;
using SevenDays.Presentation.Player;
using SevenDays.Presentation.SaveSystem;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SevenDays.Tests.PlayMode
{
    /// <summary>
    /// Kiểm va chạm trong Play Mode cho hai khu: lưới đi được, vật thể thiếu collider, camera, điểm tương tác,
    /// đi bộ thật bằng phím W và hồi phục khi rơi. Ghi báo cáo vào temporaryCachePath/collision-ID.txt.
    /// Chạy chậm nên chỉ chạy khi gọi đích danh (category CollisionAudit).
    /// </summary>
    [Category("CollisionAudit")]
    public class CollisionAuditTests
    {
        const float Cell = 0.25f, Radius = 0.25f, Step = 0.3f;
        const int VisualLayer = 31;

        Keyboard keyboard;
        Scene original;
        string save;
        AreaManager areas;
        PlayerController player;
        CharacterController body;
        InteractionSensor sensor;
        CameraDirector director;
        Transform camTarget;
        int solidMask;
        InputSettings.EditorInputBehaviorInPlayMode oldInput;
        readonly StringBuilder report = new StringBuilder();
        readonly List<string> failures = new List<string>();
        ServiceRegistry Services => GameContext.Services;

        void Log(string s) => report.AppendLine(s);
        void Fail(string s) { failures.Add(s); report.AppendLine("FAIL " + s); }

        [UnitySetUp]
        public IEnumerator StartGame()
        {
            original = SceneManager.GetActiveScene();
            save = Path.Combine(Application.temporaryCachePath, "collision-" + System.Guid.NewGuid() + ".json");
            SceneManager.sceneLoaded += RedirectSave;
            oldInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.runInBackground = true;
            keyboard = InputSystem.AddDevice<Keyboard>();
            report.Clear(); failures.Clear();
            yield return SceneManager.LoadSceneAsync("Persistent", LoadSceneMode.Additive);
            areas = Object.FindFirstObjectByType<AreaManager>();
            yield return WaitForArea("BASE");
            // Đoạn mở đầu (GDD v3.4 §6) chiếm màn hình khi vào lượt mới: bỏ qua để kiểm phần chơi.
            yield return null;
            yield return null;   // menu chính mở ở khung hình đầu
            if (Services.TryGet(out SevenDays.Presentation.Story.MainMenu menu)) menu.StartNew();
            if (Services.TryGet(out SevenDays.Presentation.Story.StoryDirector story)) story.SkipPrologue();
            yield return null; yield return null;
            if (Services.Get<GameStateStack>().Current == GameState.Cutscene)
                yield return Press(Key.Space);
            player = Object.FindFirstObjectByType<PlayerController>();
            body = player.BodyTransform.GetComponent<CharacterController>();
            sensor = Object.FindFirstObjectByType<InteractionSensor>();
            director = Object.FindFirstObjectByType<CameraDirector>();
            camTarget = (Transform)new SerializedObject(director).FindProperty("followTarget").objectReferenceValue;
            solidMask = ~((1 << body.gameObject.layer) | (1 << VisualLayer) | LayerMask.GetMask(GameLayers.CameraBlock));
        }

        void RedirectSave(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Persistent") return;
            var service = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SaveService>()).Single();
            var data = new SerializedObject(service);
            data.FindProperty("fileName").stringValue = save;
            data.FindProperty("continueOnStart").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        [UnityTearDown]
        public IEnumerator StopGame()
        {
            Time.timeScale = 1f;
            SceneManager.sceneLoaded -= RedirectSave;
            SceneManager.SetActiveScene(original);
            foreach (string name in new[] { "Area_A01", "Area_A02", "Area_A03", "Area_BASE", "Persistent" })
            {
                var scene = SceneManager.GetSceneByName(name);
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.editorInputBehaviorInPlayMode = oldInput;
            foreach (string path in new[] { save, save + ".bak", save + ".tmp" })
                if (File.Exists(path)) File.Delete(path);
        }

        IEnumerator WaitForArea(string id)
        {
            float until = Time.realtimeSinceStartup + 30;
            while (areas.IsTransitioning || areas.Current.Value != id)
            {
                Assert.Less(Time.realtimeSinceStartup, until, "Loading " + id);
                yield return null;
            }
            yield return null;
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        void SetPhase(DayPhase phase)
        {
            var clock = Services.Get<TimeManager>();
            var s = clock.Snapshot();
            s.Phase = phase;
            clock.Restore(s);
        }

        [UnityTest, Timeout(600000)] public IEnumerator Base() => Audit("BASE");
        [UnityTest, Timeout(600000)] public IEnumerator Settlement() => Audit("A01");

        // ---------------- lưới đi được ----------------
        readonly Dictionary<Vector2Int, float> grid = new Dictionary<Vector2Int, float>();
        readonly Dictionary<Vector2Int, Vector2Int> parent = new Dictionary<Vector2Int, Vector2Int>();
        readonly Dictionary<Vector2Int, List<Vector2Int>> back = new Dictionary<Vector2Int, List<Vector2Int>>();
        Vector2Int start;
        static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        static Vector3 World(Vector2Int c, float h) => new Vector3(c.x * Cell, h, c.y * Cell);
        static Vector2Int ToCell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
        Vector3 Feet(Vector2Int c) => World(c, grid[c]);
        bool Free(Vector3 feet) => !Physics.CheckCapsule(feet + Vector3.up * (Step + Radius + 0.01f), feet + Vector3.up * (1f - Radius), Radius + 0.03f, solidMask, QueryTriggerInteraction.Ignore);
        bool Ground(Vector3 at, float fromHeight, out float h)
        {
            var origin = new Vector3(at.x, fromHeight + Step + 0.05f, at.z);
            if (Physics.Raycast(origin, Vector3.down, out var hit, 4f, solidMask, QueryTriggerInteraction.Ignore)) { h = hit.point.y; return true; }
            h = 0f; return false;
        }

        void BuildGrid(Vector3 spawn)
        {
            grid.Clear(); parent.Clear(); back.Clear();
            start = ToCell(spawn);
            Ground(World(start, 0), spawn.y, out float h0);
            grid[start] = h0;
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            var holes = new List<Vector3>();
            while (queue.Count > 0 && grid.Count < 700000)
            {
                var c = queue.Dequeue();
                float h = grid[c];
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (!Ground(World(n, 0), h, out float nh))
                    {
                        if (Free(World(n, h))) holes.Add(World(n, h));
                        continue;
                    }
                    if (nh - h > Step) continue;
                    if (grid.TryGetValue(n, out float known)) { if (Mathf.Abs(known - nh) <= Step) Link(n, c); continue; }
                    if (!Free(World(n, nh))) continue;
                    grid[n] = nh; parent[n] = c; Link(n, c);
                    queue.Enqueue(n);
                }
            }
            if (holes.Count > 0) Fail($"khe/lỗ sàn: {holes.Count} ô, ví dụ {string.Join(" ", holes.Take(5))}");

            // Ô tới được nhưng không quay về spawn được = bẫy kẹt.
            var home = new HashSet<Vector2Int> { start };
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (!back.TryGetValue(c, out var list)) continue;
                foreach (var p in list) if (home.Add(p)) queue.Enqueue(p);
            }
            var traps = grid.Keys.Where(k => !home.Contains(k)).ToList();
            // Lưới có thể báo nhầm ở mép bệ: xác nhận lại bằng CharacterController thật theo 16 hướng.
            var stuck = traps.Where(t => !CanLeave(t, home)).ToList();
            Log($"Ô nghi kẹt: {traps.Count}, kẹt thật: {stuck.Count} {string.Join(" ", traps.Take(8).Select(Feet))}");
            if (stuck.Count > 0) Fail($"bẫy kẹt: {stuck.Count} ô, ví dụ {string.Join(" ", stuck.Take(5).Select(Feet))}");
            float maxR = grid.Keys.Max(k => World(k, 0).magnitude);
            float minY = grid.Values.Min(), maxY = grid.Values.Max();
            Log($"Lưới đi được: {grid.Count} ô ({grid.Count * Cell * Cell:F0} m²), bán kính xa nhất {maxR:F1} m, độ cao {minY:F2}..{maxY:F2}");
            if (minY < -0.3f) Fail($"có ô đi được dưới sàn y={minY:F2}");
        }

        bool CanLeave(Vector2Int cell, HashSet<Vector2Int> home)
        {
            var original = body.transform.position;
            bool left = false;
            for (int k = 0; k < 16 && !left; k++)
            {
                body.enabled = false; body.transform.position = Feet(cell) + Vector3.up * 0.05f; body.enabled = true;
                var dir = Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward * 0.07f;
                for (int i = 0; i < 40 && !left; i++)
                {
                    body.Move(dir + Vector3.down * 0.12f);
                    var p = body.transform.position;
                    left = home.Contains(ToCell(p)) && Flat(p, Feet(cell)) > 0.6f;
                }
            }
            player.Teleport(original, Quaternion.identity);
            return left;
        }

        // back[đích] chứa nguồn: cạnh c -> n được đi; chiều ngược lại do chính n xét khi nó được duyệt.
        void Link(Vector2Int to, Vector2Int from)
        {
            if (!back.TryGetValue(to, out var list)) back[to] = list = new List<Vector2Int>(4);
            list.Add(from);
        }

        // ---------------- vật thể nhìn thấy nhưng đi xuyên ----------------
        readonly List<GameObject> proxies = new List<GameObject>();
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        void BuildVisualProxies(Scene area)
        {
            foreach (var root in area.GetRootGameObjects())
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    if (r == null || !r.enabled || mf.sharedMesh == null) continue;
                    if (mf.GetComponentInParent<PickupPoint>() != null || mf.GetComponentInParent<NpcPlacement>() != null) continue;
                    if (r.bounds.size.magnitude < 0.3f || r.bounds.max.y < Step) continue;
                    var p = new GameObject(PathOf(mf.transform));
                    SceneManager.MoveGameObjectToScene(p, area);
                    p.layer = VisualLayer;
                    p.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    p.transform.localScale = mf.transform.lossyScale;
                    p.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    proxies.Add(p);
                }
            Physics.SyncTransforms();
        }

        void CheckPenetration()
        {
            var hits = new Dictionary<string, (int count, Vector3 at)>();
            var buffer = new Collider[32];
            foreach (var kv in grid)
            {
                var feet = World(kv.Key, kv.Value);
                int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (Step + Radius * 0.6f), feet + Vector3.up * 0.8f, Radius * 0.6f, buffer, 1 << VisualLayer, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var key = buffer[i].name;
                    hits[key] = hits.TryGetValue(key, out var v) ? (v.count + 1, v.at) : (1, feet);
                }
            }
            var grouped = hits.GroupBy(h => Short(h.Key)).Select(g => (name: g.Key, objects: g.Count(), cells: g.Sum(x => x.Value.count), at: g.First().Value.at))
                .OrderByDescending(g => g.cells).ToList();
            Log($"Đi xuyên hình hiển thị: {hits.Count} vật thể, {grouped.Count} loại");
            foreach (var g in grouped) Log($"  XUYEN {g.name} x{g.objects} ({g.cells} ô) tại {g.at}");
        }

        static string Short(string path)
        {
            var parts = path.Split('/').Select(s => s.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_', ' ', '(', ')')).ToArray();
            return string.Join("/", parts);
        }

        // ---------------- camera ----------------
        void CheckCamera()
        {
            var cam = Camera.main;
            float offset = camTarget.position.y - body.transform.position.y;
            var cells = grid.Keys.ToList();
            int stride = Mathf.Max(1, cells.Count / 1500);
            int samples = 0, occluded = 0, inside = 0, under = 0;
            var throughVisual = new Dictionary<string, int>();
            var examples = new List<string>();
            for (int i = 0; i < cells.Count; i += stride)
            {
                Vector3 pivot = Feet(cells[i]) + Vector3.up * offset;
                for (int yaw = 0; yaw < 360; yaw += 30)
                    foreach (float pitch in new[] { -20f, 15f, 60f })
                    {
                        samples++;
                        var desired = pivot + Quaternion.Euler(pitch, yaw, 0) * Vector3.back * 4f;
                        var pos = CameraDirector.ResolveCameraPosition(pivot, desired, 0.25f, LayerMask.GetMask(GameLayers.WorldGeometry, "Default"));
                        if (Physics.Linecast(pivot, pos, out var hit, solidMask, QueryTriggerInteraction.Ignore) && hit.collider.gameObject.layer != LayerMask.NameToLayer(GameLayers.Npc))
                        { occluded++; if (examples.Count < 5) examples.Add($"che bởi {hit.collider.name} ở {pivot}"); }
                        if (Physics.CheckSphere(pos, 0.09f, LayerMask.GetMask(GameLayers.WorldGeometry, "Default"), QueryTriggerInteraction.Ignore))
                        { inside++; if (examples.Count < 10) examples.Add($"camera trong collider ở {pos}"); }
                        if (pos.y < 0.02f) under++;
                        if (Physics.CheckSphere(pos, 0.09f, 1 << VisualLayer) || Physics.Linecast(pivot, pos, 1 << VisualLayer))
                        {
                            var near = Physics.Linecast(pivot, pos, out var v, 1 << VisualLayer) ? v.collider.name : Physics.OverlapSphere(pos, 0.09f, 1 << VisualLayer)[0].name;
                            var key = Short(near);
                            throughVisual[key] = throughVisual.TryGetValue(key, out var c) ? c + 1 : 1;
                        }
                    }
            }
            Log($"Camera: {samples} tư thế; bị collider chắn {occluded}; nằm trong collider {inside}; dưới sàn {under}");
            foreach (var e in examples) Log("  " + e);
            foreach (var kv in throughVisual.OrderByDescending(k => k.Value).Take(15)) Log($"  CAM-XUYEN {kv.Key}: {kv.Value}");
            if (inside + under > 0) Fail($"camera xuyên collider {inside}, dưới sàn {under}");
        }

        // ---------------- điểm tương tác ----------------
        List<Vector2Int> CellsNear(Vector3 focus, float range)
        {
            var result = new List<(float d, Vector2Int c)>();
            var centre = ToCell(focus);
            int span = Mathf.CeilToInt(range / Cell);
            for (int x = -span; x <= span; x++)
                for (int z = -span; z <= span; z++)
                {
                    var c = centre + new Vector2Int(x, z);
                    if (!grid.ContainsKey(c)) continue;
                    var p = Feet(c);
                    float flat = new Vector2(p.x - focus.x, p.z - focus.z).magnitude;
                    if (flat <= range) result.Add((flat, c));
                }
            return result.OrderBy(r => r.d).Select(r => r.c).ToList();
        }

        Vector2Int standing;
        IEnumerator Approach(MonoBehaviour target)
        {
            var it = (IInteractable)target;
            var tried = 0;
            var winner = "không có";
            standing = start;
            var candidates = CellsNear(it.FocusPoint, 2.0f).Where(c => Vector3.Distance(Feet(c), new Vector3(it.FocusPoint.x, Feet(c).y, it.FocusPoint.z)) > 0.4f).ToList();
            for (int i = 0; i < candidates.Count && tried < 12; i += 3, tried++)
            {
                var feet = Feet(candidates[i]) + Vector3.up * 0.05f;
                var look = it.FocusPoint - feet; look.y = 0;
                player.Teleport(feet, Quaternion.LookRotation(look.normalized));
                Physics.SyncTransforms();
                yield return null;
                yield return null;
                if (ReferenceEquals(sensor.Current, it)) { standing = candidates[i]; yield break; }
                if (sensor.Current != null) winner = ((MonoBehaviour)sensor.Current).name;
            }
            winner = $"{candidates.Count} ô đứng được, mục tiêu khác: {winner}";
            Fail($"không chọn được '{target.name}' ({target.GetType().Name}) tại {it.FocusPoint}: {winner}");
        }

        // ---------------- đi bộ thật ----------------
        List<Vector3> PathTo(Vector2Int goal)
        {
            var path = new List<Vector3>();
            for (var c = goal; ; c = parent[c])
            {
                path.Add(Feet(c));
                if (c == start) break;
            }
            path.Reverse();
            return path;
        }

        bool Straight(Vector3 a, Vector3 b)
        {
            float length = Vector3.Distance(a, b);
            for (float d = 0; d < length; d += 0.1f)
            {
                var p = Vector3.Lerp(a, b, d / length);
                if (!Ground(p, p.y, out float h) || Mathf.Abs(h - p.y) > Step) return false;
                if (Physics.CheckCapsule(new Vector3(p.x, h + 0.58f, p.z), new Vector3(p.x, h + 0.75f, p.z), Radius + 0.06f, solidMask, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        IEnumerator Walk(string label, Vector2Int goal, Vector3 spawn)
        {
            SetPhase(DayPhase.Day);
            player.Teleport(spawn, Quaternion.identity);
            yield return null;
            var path = PathTo(goal);
            int index = 0;
            float best = float.MaxValue, since = 0f, simulated = 0f;
            Time.timeScale = 3f;
            while (index < path.Count - 1 || Flat(body.transform.position, path[path.Count - 1]) > 0.5f)
            {
                // Bước vào lòng cổng tự mở bảng chọn đích: coi như đã tới, đóng bảng để đi tiếp.
                if (Services.TryGet(out PortalMenuState portalMenu) && portalMenu.Visible)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    break;
                }
                var pos = body.transform.position;
                // Điểm đường gần nhất phía trước (đi tắt góc vẫn được tính là đã qua).
                int nearest = index;
                for (int i = index + 1; i <= Mathf.Min(path.Count - 1, index + 40); i++)
                    if (Flat(pos, path[i]) <= Flat(pos, path[nearest])) nearest = i;
                index = nearest;
                int aim = Mathf.Min(path.Count - 1, index + 1);
                for (int i = Mathf.Min(path.Count - 1, index + 20); i > aim; i--)
                    if (Straight(new Vector3(pos.x, path[index].y, pos.z), path[i])) { aim = i; break; }
                var to = path[aim] - pos;
                // Camera bám sau lưng: lái bằng cách xoay thân nhân vật rồi bấm W.
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                body.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                director.SnapBehindPlayer(yaw);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return null;
                simulated += Time.deltaTime; since += Time.deltaTime;
                float remaining = (path.Count - index) * Cell + Flat(body.transform.position, path[index]);
                if (remaining < best - 0.3f) { best = remaining; since = 0f; }
                if (body.transform.position.y < -0.5f) { Fail($"đi tới {label}: rơi tại {body.transform.position}"); break; }
                if (since > 4f || simulated > 150f) { Fail($"đi tới {label}: kẹt tại {body.transform.position}, còn ~{remaining:F1} m (đích {path[path.Count - 1]})"); break; }
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Time.timeScale = 1f;
            Log($"Đi bộ tới {label}: {simulated:F1} s");
            yield return null;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // Ép CharacterController theo nhiều hướng từ các ô ngẫu nhiên: không được thoát, rơi hay lọt vào chỗ không về được.
        void Fuzz()
        {
            var random = new System.Random(1234);
            var cells = grid.Keys.ToList();
            int escaped = 0, fell = 0, outside = 0, moves = 0;
            var examples = new List<string>();
            var buffer = player.transform.position;
            for (int i = 0; i < 2500; i++)
            {
                var from = Feet(cells[random.Next(cells.Count)]) + Vector3.up * 0.05f;
                body.enabled = false; body.transform.position = from; body.enabled = true;
                float angle = (float)(random.NextDouble() * Mathf.PI * 2);
                var dir = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * 0.12f;
                for (int step = 0; step < 40; step++) { body.Move(dir + Vector3.down * 0.15f); moves++; }
                var end = body.transform.position;
                if (end.y < -0.3f) { fell++; if (examples.Count < 6) examples.Add($"rơi từ {from} tới {end}"); continue; }
                var c = ToCell(end);
                bool known = false;
                for (int x = -2; x <= 2 && !known; x++) for (int z = -2; z <= 2 && !known; z++) known = grid.ContainsKey(c + new Vector2Int(x, z));
                if (!known) { outside++; if (examples.Count < 6) examples.Add($"ra ngoài lưới từ {from} tới {end}"); }
            }
            player.Teleport(Feet(start) + Vector3.up * 0.05f, Quaternion.identity);
            Log($"Fuzz: 2500 đợt đẩy ({moves} bước): rơi {fell}, lọt ngoài vùng đi được {outside}");
            foreach (var e in examples) Log("  " + e);
            if (fell + outside + escaped > 0) Fail($"fuzz: rơi {fell}, ngoài vùng {outside}");
        }

        IEnumerator Recovery()
        {
            var safe = Feet(start) + Vector3.up * 0.05f;
            player.Teleport(safe, Quaternion.identity);
            for (int i = 0; i < 20; i++) yield return null;
            var before = body.transform.position;
            body.enabled = false; body.transform.position = new Vector3(before.x + 2f, -4f, before.z); body.enabled = true;
            for (int i = 0; i < 10; i++) yield return null;
            var after = body.transform.position;
            Log($"Hồi phục Y<-3: {before} -> {after}");
            if (after.y < -0.3f || Flat(after, before) > 0.5f) Fail($"không hồi phục khi rơi: {after}");
        }

        // ---------------- kịch bản chính ----------------
        IEnumerator Audit(string id)
        {
            Log("=== " + id + " ===");
            if (id != "BASE") { Assert.IsTrue(areas.GoTo(new AreaId(id))); }
            yield return WaitForArea(id);
            for (int i = 0; i < 30; i++) yield return null;
            var scene = SceneManager.GetSceneByName("Area_" + id);
            var spawn = body.transform.position;
            Log($"Spawn {spawn}, grounded={body.isGrounded}");
            if (!body.isGrounded) Fail("spawn không chạm sàn");

            BuildGrid(spawn);
            yield return null;
            BuildVisualProxies(scene);
            CheckPenetration();
            yield return null;
            CheckCamera();
            yield return null;
            foreach (var p in proxies) Object.Destroy(p);
            proxies.Clear();
            yield return null;

            // Mọi anchor nhặt (mọi seed) và điểm NPC ngày/đêm phải với tới được.
            int anchorsChecked = 0;
            foreach (var kind in new[] { AnchorKind.PickupCandidate, AnchorKind.NpcDayPoint, AnchorKind.NpcNightPoint })
                foreach (var a in AnchorQuery.Find(scene, kind))
                {
                    anchorsChecked++;
                    bool ok = WorldStandingPosition.TryFind(a.transform.position, kind == AnchorKind.PickupCandidate ? 6f : 4f, out var feet);
                    if (!ok || CellsNear(feet, 1.8f).Count == 0) Fail($"{kind} {a.Id} không tới được (tại {a.transform.position}, chỗ đứng {feet})");
                }
            Log($"Anchor nhặt/NPC đã kiểm: {anchorsChecked}");

            // Tương tác thật bằng cảm biến, ngày và đêm.
            var walkGoals = new List<(string, Vector2Int)>();
            foreach (var phase in new[] { DayPhase.Day, DayPhase.Night })
            {
                SetPhase(phase);
                Services.Get<GameStateStack>().Remove(GameState.Cutscene);
                for (int i = 0; i < 5; i++) yield return null;
                var targets = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>())
                    .Where(m => m is IInteractable && m.GetComponents<Collider>().Concat(m.GetComponentsInChildren<Collider>()).Any(c => c.enabled)).ToArray();
                Log($"{phase}: {targets.Length} điểm tương tác: {string.Join(", ", targets.Select(t => t.name))}");
                foreach (var t in targets)
                {
                    int before = failures.Count;
                    yield return Approach(t);
                    if (phase == DayPhase.Day && failures.Count == before) walkGoals.Add((t.name, standing));
                }
            }

            SetPhase(DayPhase.Day);
            yield return null;
            Fuzz();
            yield return Recovery();

            foreach (var (label, goal) in walkGoals) yield return Walk(label, goal, spawn);

            yield return UseInteractables(scene, id);

            Log($"KẾT QUẢ {id}: {(failures.Count == 0 ? "ĐẠT" : "KHÔNG ĐẠT (" + failures.Count + ")")}");
            File.WriteAllText(Path.Combine(Application.temporaryCachePath, $"collision-{id}.txt"), report.ToString());
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        // Bấm E thật: nhặt, khoang sửa (vào/thoát, camera), cổng.
        IEnumerator UseInteractables(Scene scene, string id)
        {
            SetPhase(DayPhase.Day);
            yield return null;
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>()).Where(m => m is IInteractable).ToArray();
            var state = Services.Get<GameStateStack>();

            int picked = 0, pickups = 0;
            foreach (var p in all.OfType<PickupPoint>().Where(p => p.CanInteract(out _)))
            {
                pickups++;
                yield return Approach(p);
                yield return Press(Key.E);
                if (!p.IsPicked && p.Prompt.StartsWith("E")) yield return Press(Key.E);   // phế liệu: lần đầu quét, lần hai lấy
                if (p.IsPicked == p.Takeable) picked++; else Fail("bấm E không nhặt được " + p.PointId);
            }
            Log($"Nhặt bằng E: {picked}/{pickups}");

            foreach (var bay in all.Where(m => m.GetType().Name == "RepairBay"))
            {
                // Bộ phận đã sửa sẵn thì khoang khóa, chỉ còn dòng "Đã sửa xong".
                if (!((IInteractable)bay).CanInteract(out var why))
                {
                    Log($"Khoang {bay.name}: khóa ({why})");
                    if (why != "Đã sửa xong") Fail("khoang " + bay.name + " khóa sai lý do");
                    continue;
                }
                yield return Approach(bay);
                var feet = body.transform.position;
                yield return Press(Key.E);
                yield return new WaitForSecondsRealtime(1.2f);
                var cam = Camera.main.transform.position;
                bool entered = director.Mode == CameraMode.Anchored;
                int mask = LayerMask.GetMask(GameLayers.WorldGeometry, "Default");
                bool clipped = Physics.CheckSphere(cam, Camera.main.nearClipPlane, mask, QueryTriggerInteraction.Ignore);
                yield return Press(Key.Escape);
                yield return new WaitForSecondsRealtime(1.2f);
                var outCam = Camera.main.transform.position;
                bool exitClipped = Physics.CheckSphere(outCam, Camera.main.nearClipPlane, mask, QueryTriggerInteraction.Ignore);
                Log($"Khoang {bay.name}: vào={entered}, camera kẹt trong vật={clipped}, thoát={state.Current}, người lệch {Flat(feet, body.transform.position):F2} m, camera sau thoát kẹt={exitClipped}");
                if (!entered || state.Current != GameState.Playing || clipped || exitClipped || Flat(feet, body.transform.position) > 0.1f) Fail("khoang " + bay.name);
            }

            var portal = all.OfType<PortalInteractable>().FirstOrDefault();
            if (portal == null) { Fail("không có cổng"); yield break; }
            // Cổng căn cứ chỉ bật sau R05 (GDD v3.4 §5.2): khóa trước, mở sau.
            if (!portal.CanInteract(out var gateReason))
            {
                Log("Cổng khóa đúng thiết kế: " + gateReason);
                Services.Get<MachineState>().ForceComplete("R05");
            }
            yield return Approach(portal);
            yield return Press(Key.E);
            var menu = Services.Get<PortalMenuState>();
            if (!menu.Visible) { Fail("cổng không mở menu"); yield break; }
            int index = menu.Entries.FindIndex(e => e.Open);
            var dest = menu.Entries[index].AreaId;
            yield return Press((Key)((int)Key.Digit1 + index));
            yield return WaitForArea(dest);
            for (int i = 0; i < 20; i++) yield return null;
            Log($"Cổng {id} -> {dest}: tới nơi {body.transform.position}, grounded={body.isGrounded}");
            if (!body.isGrounded) Fail("qua cổng không chạm sàn");
        }
    }
}
#endif
