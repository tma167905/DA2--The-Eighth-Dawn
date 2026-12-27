using System;
using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace SevenDays.EditorTools.Layout
{
    /// <summary>
    /// Bố trí lại môi trường theo <see cref="LayoutPlan"/> (chạy trong Editor, kết quả lưu vào scene, không sinh lại khi Play):
    /// 1) đường Catmull-Rom theo điểm đến thật, 2) nhà quay mặt tiền về đường gần nhất kèm mòn ra cửa, 3) tô lại nền (đường, sân đất
    /// hình hữu cơ), 4) cụm đá lớn–vừa–nhỏ và tinh thể, 5) cây theo mặt nạ nhiễu + Poisson bán kính thay đổi, 6) bụi/hoa/nấm quanh gốc,
    /// ven đường và rìa bản đồ, 7) trang trí sân riêng cho từng nhà, 8) biển chỉ đường, 9) cỏ theo cụm.
    /// Seed cố định nên chạy lại ra đúng bố cục cũ. Vật có <see cref="LayoutLock"/> không bị dời hay xoá.
    /// Vị trí gameplay (cổng, NPC, điểm nhặt, công trình nhiệm vụ, anchor) không bị dời.
    /// Menu: SevenDays/Build/Bố cục môi trường (A01, BASE).
    /// </summary>
    public static class EnvironmentLayoutBuilder
    {
        const string RootName = "Layout", LockedRootName = "Layout (đã khoá)";
        const string Models = "Assets/Art/Models/", Props = "Assets/_Project/Prefabs/ThirdParty/PropFoundry/";

        [MenuItem("SevenDays/Build/Bố cục môi trường (A01, BASE)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var id in new[] { "A01", "BASE" })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/_Project/Scenes/Area_{id}.unity", OpenSceneMode.Single);
                Build(scene, LayoutPlan.For(id));
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        public static void Build(Scene scene, LayoutPlan plan)
        {
            if (plan == null) return;
            if (plan.area == "BASE") { BaseHub.Shrink(scene); BaseHub.Arrange(scene); }
            else if (plan.area == "A01") BaseHub.OrientVillageGate(scene);
            int rests = BaseHub.RemoveRestSpots(scene);
            BaseHub.PortalColliders(scene);
            var c = new Ctx(scene, plan);
            if (!c.Ready) return;
            c.ClearOld();
            c.SamplePaths();
            c.FaceFixedBuildings();
            c.PlaceHouses();
            c.SamplePaths();          // thêm mòn ra cửa nhà
            c.PaintGround();
            c.PlaceRocks();
            c.PlaceTrees();
            c.PlaceUnderstory();
            c.DecorateYards();
            c.PlaceProps();
            c.PlaceSigns();
            c.SolidifyProps();
            if (rests > 0) Debug.Log($"[Layout] {plan.area}: bỏ {rests} bệ nghỉ");
            ArtUnify.ArrangeTrees(scene, plan.area);   // bỏ cây thừa đã duyệt, kéo cây lòi mép vào trong
            ArtUnify.Bushes(scene);
            Physics.SyncTransforms();
            GrassClumpBuilder.Build(scene, plan.area, plan.seed, c.GrassKeep);
            GrassClumpBuilder.BuildFlowers(scene, plan.area, plan.area == "BASE" ? 141 : 173);   // hoa theo cỏ vừa dựng
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[Layout] {plan.area}: {c.Report()}");
        }

        // =====================================================================

        sealed class Ctx
        {
            readonly Scene _scene; readonly LayoutPlan _p; readonly Random _rng;
            readonly Transform _art, _decor, _sites, _anchors, _story, _env;
            Transform _root, _gTrees, _gRocks, _gFlora, _gYards, _gSigns;
            Collider _floor;
            Meadow _meadow;
            public bool Ready;

            // đường: mẫu dọc tâm đường, có nửa bề rộng
            struct Sample { public Vector2 p, t; public float hw; public LayoutPlan.Tier tier; }
            readonly List<Sample> _samples = new List<Sample>();
            readonly Dictionary<(int, int), List<int>> _grid = new Dictionary<(int, int), List<int>>();
            readonly List<LayoutPlan.PathSpec> _trails = new List<LayoutPlan.PathSpec>();

            // vùng cấm
            struct Box { public Vector2 c, h; public float yaw; public string name; }
            readonly List<Box> _blockers = new List<Box>();
            readonly List<Vector2> _interact = new List<Vector2>();
            readonly List<(Vector2 p, Vector2 f)> _doors = new List<(Vector2, Vector2)>();
            readonly List<(Vector2 c, Vector2 f, Vector2 size, float yaw, int kit, float y)> _houses = new List<(Vector2, Vector2, Vector2, float, int, float)>();
            readonly List<(Vector2 p, float r)> _bigRocks = new List<(Vector2, float)>();
            readonly List<(Vector2 p, int species)> _trees = new List<(Vector2, int)>();
            readonly Dictionary<string, float> _nativeHeight = new Dictionary<string, float>();
            int _rocks, _crystals, _flora, _yardItems, _signs;

            public Ctx(Scene scene, LayoutPlan plan)
            {
                _scene = scene; _p = plan; _rng = new Random(plan.seed);
                _art = Root("Dawn Landscape"); _decor = Root("Decor"); _sites = Root("Sites"); _anchors = Root("Anchors"); _story = Root("Story"); _env = Root("Environment");
                if (_art == null || _sites == null) { Debug.LogError("[Layout] Scene thiếu Dawn Landscape/Sites: " + scene.name); return; }
                _floor = _env != null ? _env.Find("Floor")?.GetComponent<Collider>() : null;
                _meadow = Meadow.Find(_art);
                Physics.SyncTransforms();
                CollectBlockers();
                Ready = true;
            }

            Transform Root(string n) { foreach (var r in _scene.GetRootGameObjects()) if (r.name == n) return r.transform; return null; }
            static bool Locked(Transform t) => t != null && t.GetComponentInParent<LayoutLock>(true) != null;
            float R01() => (float)_rng.NextDouble();
            float Rand(float a, float b) => a + (b - a) * R01();

            // ---------------- dọn bản cũ ----------------

            public void ClearOld()
            {
                var old = _scene.GetRootGameObjects();
                foreach (var r in old)
                    if (r.name == RootName)
                    {
                        var keep = new List<Transform>();
                        foreach (var t in r.GetComponentsInChildren<LayoutLock>(true)) keep.Add(t.transform);
                        if (keep.Count > 0)
                        {
                            var holder = Root(LockedRootName) ?? new GameObject(LockedRootName).transform;
                            SceneManager.MoveGameObjectToScene(holder.gameObject, _scene);
                            foreach (var t in keep) t.SetParent(holder, true);
                        }
                        Object.DestroyImmediate(r);
                    }

                var doomed = new List<GameObject>();
                foreach (Transform t in _art)
                {
                    string n = t.name;
                    if ((n.StartsWith("SM_ENV_01") || n.StartsWith("SM_ENV_02") || n.StartsWith("SM_ENV_03") || n.StartsWith("SM_ENV_04") || n.StartsWith("SM_ENV_05") || n.StartsWith("SM_ENV_12")) && !Locked(t))
                        doomed.Add(t.gameObject);
                }
                var berries = new List<Vector2>();
                foreach (Transform t in _sites) if (t.name.StartsWith("BuiQua")) berries.Add(XZ(t.position));
                if (_decor != null)
                    foreach (Transform t in _decor)
                    {
                        string n = t.name;
                        bool flora = n.StartsWith("PF_Boulder") || n.StartsWith("PF_Rock") || n.StartsWith("PF_Bush") || n.StartsWith("PF_Daisy") || n.StartsWith("PF_Tulip") || n.StartsWith("PF_Mushroom");
                        if (!flora || Locked(t)) continue;
                        if (n.StartsWith("PF_Bush") && berries.Exists(b => (b - XZ(t.position)).sqrMagnitude < 2.5f)) continue;   // bụi quả (điểm nhặt) giữ nguyên
                        doomed.Add(t.gameObject);
                    }
                foreach (var go in doomed) Object.DestroyImmediate(go);

                _root = new GameObject(RootName).transform;
                SceneManager.MoveGameObjectToScene(_root.gameObject, _scene);
                _gTrees = Group("Cây"); _gRocks = Group("Đá và tinh thể"); _gFlora = Group("Bụi, hoa, nấm"); _gYards = Group("Sân nhà"); _gSigns = Group("Biển chỉ đường");
                Physics.SyncTransforms();
                CollectBlockers();
            }

            Transform Group(string n) { var g = new GameObject(n).transform; g.SetParent(_root, false); return g; }

            void CollectBlockers()
            {
                _blockers.Clear(); _interact.Clear();
                foreach (var root in new[] { _sites, _story })
                {
                    if (root == null) continue;
                    foreach (var col in root.GetComponentsInChildren<Collider>(true))
                    {
                        if (col.isTrigger || !col.enabled) continue;
                        string n = col.name;
                        if (n == "NgoaiO" || n.StartsWith("DaLon")) continue;   // đồng cỏ phẳng; đá trang trí sẽ dời
                        var b = col.bounds;
                        _blockers.Add(new Box { c = XZ(b.center), h = new Vector2(b.extents.x, b.extents.z), name = n });
                    }
                }
                foreach (Transform t in _art)
                    if (t.name.EndsWith(" body") && t.name.StartsWith("SM_HOUSE") == false)
                    {
                        var col = t.GetComponent<Collider>();
                        if (col != null) _blockers.Add(new Box { c = XZ(col.bounds.center), h = new Vector2(col.bounds.extents.x, col.bounds.extents.z), name = t.name });
                    }
                int mask = LayerMask.GetMask(GameLayers.Interactable, GameLayers.Npc, GameLayers.Anchor, GameLayers.Portal);
                foreach (var r in _scene.GetRootGameObjects())
                {
                    if (r.name == RootName) continue;
                    foreach (var t in r.GetComponentsInChildren<Transform>(true))
                        if ((mask & (1 << t.gameObject.layer)) != 0 || t.name.StartsWith("CandMarker") || t.name.StartsWith("PickupCandidate") || t.name.StartsWith("NpcDayPoint") || t.name.StartsWith("NpcNightPoint"))
                            _interact.Add(XZ(t.position));
                }
            }

            // ---------------- đường ----------------

            public void SamplePaths()
            {
                _samples.Clear(); _grid.Clear();
                var all = new List<LayoutPlan.PathSpec>(_p.paths); all.AddRange(_trails);
                int pi = 0;
                foreach (var path in all)
                {
                    var pts = path.points;
                    float travelled = 0f; Vector2 last = pts[0];
                    for (int i = 0; i < pts.Length - 1; i++)
                    {
                        Vector2 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];
                        int steps = Mathf.Max(2, Mathf.CeilToInt((p2 - p1).magnitude / 0.35f));
                        for (int s = 0; s <= steps; s++)
                        {
                            if (s == 0 && i > 0) continue;
                            float u = s / (float)steps;
                            var pos = CatmullRom(p0, p1, p2, p3, u);
                            var tan = (CatmullRom(p0, p1, p2, p3, Mathf.Min(1f, u + 0.02f)) - CatmullRom(p0, p1, p2, p3, Mathf.Max(0f, u - 0.02f))).normalized;
                            travelled += (pos - last).magnitude; last = pos;
                            float vary = 1f + (Fbm(travelled * 0.18f + pi * 7.3f, _p.seed * 0.01f) - 0.5f) * 0.22f;   // bề rộng đổi ±11 %
                            AddSample(new Sample { p = pos, t = tan, hw = path.width * 0.5f * vary, tier = path.tier });
                        }
                    }
                    pi++;
                }
                // Nút giao: nở rộng nhẹ chỗ hai đường gặp nhau.
                for (int i = 0; i < _samples.Count; i++)
                {
                    var s = _samples[i];
                    foreach (var j in Near(s.p, 2))
                        if (Mathf.Abs(Vector2.Dot(_samples[j].t, s.t)) < 0.7f && (_samples[j].p - s.p).sqrMagnitude < 2.2f) { s.hw *= 1.14f; _samples[i] = s; break; }
                }
            }

            void AddSample(Sample s)
            {
                _samples.Add(s);
                var k = Cell(s.p);
                if (!_grid.TryGetValue(k, out var l)) _grid[k] = l = new List<int>();
                l.Add(_samples.Count - 1);
            }

            static (int, int) Cell(Vector2 p) => (Mathf.FloorToInt(p.x / 2f), Mathf.FloorToInt(p.y / 2f));

            IEnumerable<int> Near(Vector2 p, int ring)
            {
                var (cx, cz) = Cell(p);
                for (int x = cx - ring; x <= cx + ring; x++)
                    for (int z = cz - ring; z <= cz + ring; z++)
                        if (_grid.TryGetValue((x, z), out var l)) foreach (var i in l) yield return i;
            }

            /// <summary>Khoảng cách có dấu tới mép đường gần nhất (âm = trên đường).</summary>
            float PathDist(Vector2 p, out int nearest)
            {
                nearest = -1; float best = 1e9f;
                for (int ring = 2; ring <= 8 && nearest < 0; ring += 3)
                    foreach (var i in Near(p, ring))
                    {
                        float d = (p - _samples[i].p).magnitude - _samples[i].hw;
                        if (d < best) { best = d; nearest = i; }
                    }
                if (nearest < 0) for (int i = 0; i < _samples.Count; i++) { float d = (p - _samples[i].p).magnitude - _samples[i].hw; if (d < best) { best = d; nearest = i; } }
                return best;
            }

            float PathDist(Vector2 p) => PathDist(p, out _);

            static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
            {
                float t2 = t * t, t3 = t2 * t;
                return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
            }

            // ---------------- công trình ----------------

            public void FaceFixedBuildings()
            {
                foreach (var (name, target) in _p.faceToPath)
                {
                    var t = _art.Find(name);
                    if (t == null || Locked(t)) continue;
                    var c = XZ(t.position);
                    var dir = (target - c).normalized;
                    float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                    float snap = Mathf.Round(yaw / 90f) * 90f;   // hộp va chạm của công trình thẳng trục: chỉ lệch tối đa 12°
                    yaw = snap + Mathf.Clamp(Mathf.DeltaAngle(snap, yaw), -12f, 12f);
                    t.rotation = Quaternion.Euler(270f, yaw, 0f);
                }
            }

            public void PlaceHouses()
            {
                _trails.Clear(); _houses.Clear(); _doors.Clear();
                var pool = new List<Transform>();
                foreach (Transform t in _art) if (t.name.StartsWith("SM_HOUSE") && !t.name.EndsWith(" body") && !Locked(t)) pool.Add(t);
                foreach (var slot in _p.houses)
                {
                    Transform house = null; float bestD = 1e9f;
                    foreach (var t in pool)
                        if (t.name.StartsWith(slot.model)) { float d = (XZ(t.position) - slot.at).sqrMagnitude; if (d < bestD) { bestD = d; house = t; } }
                    if (house == null) { Debug.LogWarning("[Layout] Không còn nhà " + slot.model + " cho ô " + slot.at); continue; }
                    pool.Remove(house);
                    Transform body = null; float bd = 1e9f;
                    foreach (Transform t in _art) if (t.name == house.name + " body") { float d = (t.position - house.position).sqrMagnitude; if (d < bd) { bd = d; body = t; } }

                    // kích thước nền nhà khi mặt tiền quay về -Z
                    house.rotation = Quaternion.Euler(270f, 180f, 0f);
                    var b = Bounds(house);
                    var size = new Vector2(b.size.x, b.size.z);

                    PathDist(slot.at, out int qi);
                    var q = _samples[qi];
                    var dir = (q.p - slot.at).normalized;
                    float hd = size.y * 0.5f;
                    var c = q.p - dir * (q.hw + slot.setback + hd);
                    float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + slot.yawBias + Rand(-4f, 4f);
                    var f = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));

                    // tránh chồng lên nhà khác / công trình: lùi dần ra sau
                    for (int k = 0; k < 8 && Overlaps(c, size * 0.5f + Vector2.one * 0.6f, yaw); k++) c -= f * 0.5f;

                    float y = GroundMin(c, size * 0.5f, yaw) - 0.03f;
                    house.SetPositionAndRotation(new Vector3(c.x, y, c.y), Quaternion.Euler(270f, yaw, 0f));
                    if (body != null) body.SetPositionAndRotation(new Vector3(c.x, y + 2f, c.y), Quaternion.Euler(0f, yaw, 0f));

                    var door = c + f * hd;
                    _doors.Add((door, f));
                    _houses.Add((c, f, size, yaw, slot.kit, y));
                    _blockers.Add(new Box { c = c, h = size * 0.5f, yaw = yaw, name = house.name });
                    // mòn từ cửa ra đường, cong nhẹ
                    var side = new Vector2(f.y, -f.x) * Rand(-0.35f, 0.35f);
                    var end = q.p - dir * q.hw * 0.3f;
                    var mid = Vector2.Lerp(door, end, 0.5f) + side;
                    _trails.Add(new LayoutPlan.PathSpec("Mòn ra cửa " + house.name, LayoutPlan.Tier.Trail, Rand(0.85f, 1.1f), door - f * 0.3f, door + f * 0.6f, mid, end));
                }
            }

            bool Overlaps(Vector2 c, Vector2 h, float yaw)
            {
                foreach (var b in _blockers)
                {
                    var hb = b.h; var ha = RotExtents(h, yaw); var hbb = RotExtents(hb, b.yaw);
                    if (Mathf.Abs(c.x - b.c.x) < ha.x + hbb.x && Mathf.Abs(c.y - b.c.y) < ha.y + hbb.y) return true;
                }
                return false;
            }

            static Vector2 RotExtents(Vector2 h, float yaw)
            {
                float s = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)), co = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad));
                return new Vector2(h.x * co + h.y * s, h.x * s + h.y * co);
            }

            bool InBlocker(Vector2 p, float margin, bool allowYards = false)
            {
                foreach (var b in _blockers)
                {
                    if (allowYards && (b.name == "BaiDa" || b.name == "BaiPheLieu")) continue;
                    var d = p - b.c;
                    float a = -b.yaw * Mathf.Deg2Rad;
                    var l = new Vector2(d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a));
                    if (Mathf.Abs(l.x) < b.h.x + margin && Mathf.Abs(l.y) < b.h.y + margin) return true;
                }
                return false;
            }

            // ---------------- nền ----------------

            public void PaintGround()
            {
                if (_meadow == null) { Debug.LogWarning("[Layout] Không thấy lưới nền cỏ, bỏ qua tô đường."); return; }
                var colors = _meadow.Colors;
                var gA = new Color(0.538f, 0.688f, 0.325f); var gB = new Color(0.671f, 0.767f, 0.381f);
                var sandA = new Color(0.912f, 0.802f, 0.613f); var sandB = new Color(0.86f, 0.745f, 0.555f);
                var mid = new Color(0.74f, 0.72f, 0.45f);
                for (int i = 0; i < colors.Length; i++)
                {
                    var v = _meadow.World[i]; var p = new Vector2(v.x, v.z);
                    var old = colors[i];
                    // mọi màu ngả vàng/cát (đường cũ và viền chuyển tiếp của nó) về lại màu cỏ; shader vẽ viền sáng ở màu này nên sót là thành vệt
                    Color grass = old.g - old.r < 0.08f ? Color.Lerp(gA, gB, Fbm(p.x * 0.08f + 11f, p.y * 0.08f)) : old;
                    float s = PathDist(p) + (Fbm(p.x * 0.9f, p.y * 0.9f + 3f) - 0.5f) * 0.28f;
                    foreach (var d in _p.dirt) s = Mathf.Min(s, DirtDist(d, p));
                    Color c;
                    var sand = Color.Lerp(sandA, sandB, Fbm(p.x * 0.35f + 5f, p.y * 0.35f));
                    if (s <= 0f) c = sand;
                    else if (s < 0.6f) { float t = s / 0.6f; c = t < 0.5f ? Color.Lerp(sand, mid, t * 2f) : Color.Lerp(mid, grass, (t - 0.5f) * 2f); }
                    else c = grass;
                    c.a = old.a;
                    colors[i] = c;
                }
                _meadow.Apply(colors);
            }

            float DirtDist(LayoutPlan.DirtPatch d, Vector2 p)
            {
                var q = p - d.at; float a = -d.angle * Mathf.Deg2Rad;
                var l = new Vector2(q.x * Mathf.Cos(a) - q.y * Mathf.Sin(a), q.x * Mathf.Sin(a) + q.y * Mathf.Cos(a));
                float e = Mathf.Sqrt((l.x / d.radii.x) * (l.x / d.radii.x) + (l.y / d.radii.y) * (l.y / d.radii.y));
                e += (Fbm(p.x * 0.32f + 2f, p.y * 0.32f) - 0.5f) * 0.42f;   // mép méo, không thành elip tròn trịa
                return (e - 1f) * Mathf.Min(d.radii.x, d.radii.y);
            }

            // ---------------- đá và tinh thể ----------------

            public void PlaceRocks()
            {
                var dalon = new List<Transform>();
                foreach (Transform t in _sites) if (t.name.StartsWith("DaLon") && !Locked(t)) dalon.Add(t);
                var oldCrystals = new List<Transform>();
                foreach (Transform t in _art) if (t.name.StartsWith("SM_A01_08_Crystal") && !Locked(t)) oldCrystals.Add(t);

                foreach (var site in _p.rocks)
                {
                    float s = site.scale;
                    float fa = site.frontDeg * Mathf.Deg2Rad;
                    var front = new Vector2(Mathf.Sin(fa), Mathf.Cos(fa));
                    var back = -front; var side = new Vector2(front.y, -front.x);
                    float highSide = R01() < 0.5f ? -1f : 1f;   // một phía cao, một phía thấp
                    var bigs = new List<Transform>();

                    // lớn: 1 (bãi đá: 3 vì có năm cột đá cũ cần chỗ)
                    int nBig = site.gameplayYard ? 3 : 1;
                    for (int i = 0; i < nBig; i++)
                    {
                        // khối chính và hai khối phụ ở độ sâu, khoảng cách khác nhau: không xếp thành hàng
                        float lateral = i == 0 ? highSide * Rand(0f, 0.8f) : (i == 1 ? -highSide * Rand(2.2f, 3.0f) : highSide * Rand(1.8f, 2.6f));
                        var at = site.at + back * (i == 0 ? Rand(0.3f, 0.8f) : Rand(1.2f, 2.2f)) * s + side * lateral * s;
                        var go = Rock(at, Rand(1.7f, 2.4f) * s * (i == 0 ? 1f : i == 1 ? 0.7f : 0.85f), Pick("PF_Boulder", "SM_ENV_05_Rock_Mossy", "PF_Boulder"), 6f, Rand(0.15f, 0.3f), true, site.gameplayYard);
                        if (go != null) { bigs.Add(go.transform); _bigRocks.Add((XZ(go.transform.position), 1.4f * s)); }
                    }
                    // vừa: 2–4 (bãi đá: nhiều hơn), dồn về phía cao
                    int nMed = site.gameplayYard ? 5 : 2 + _rng.Next(3);
                    for (int i = 0; i < nMed; i++)
                    {
                        float ang = (Rand(-100f, 100f) + highSide * 25f) * Mathf.Deg2Rad;
                        var dir = Rotate(back, ang);
                        var at = site.at + dir * Rand(1.1f, 2.4f) * s * (site.gameplayYard ? 1.8f : 1f);
                        var go = Rock(at, Rand(0.75f, 1.25f) * s, Pick("SM_ENV_05_Rock_Mossy", "PF_RockCluster", "PF_Rock", "PF_Boulder"), 10f, Rand(0.15f, 0.35f), true, site.gameplayYard);
                        if (go != null) { bigs.Add(go.transform); _bigRocks.Add((XZ(go.transform.position), 0.8f * s)); }
                    }
                    // nhỏ 4–8 và vụn: toả ra ngoài, thưa dần, ít ở phía trước
                    int nSmall = 4 + _rng.Next(5) + (site.gameplayYard ? 4 : 0);
                    for (int i = 0; i < nSmall; i++)
                    {
                        var dir = Rotate(back, Rand(-120f, 120f) * Mathf.Deg2Rad);   // ít ở phía trước: chừa khoảng đứng
                        var at = site.at + dir * Rand(1.8f, 3.4f) * s * (site.gameplayYard ? 1.6f : 1f);
                        Rock(at, Rand(0.25f, 0.5f) * Mathf.Max(0.7f, s), Pick("PF_Rock", "SM_ENV_05_Rock_Mossy", "PF_Rock"), 16f, Rand(0.2f, 0.4f), false, site.gameplayYard);
                    }
                    int nDebris = 3 + _rng.Next(5);
                    for (int i = 0; i < nDebris; i++)
                    {
                        var dir = Rotate(back, Rand(-145f, 145f) * Mathf.Deg2Rad);
                        Rock(site.at + dir * Rand(3f, 5f) * Mathf.Max(0.8f, s), Rand(0.1f, 0.2f), "PF_Rock", 25f, Rand(0.2f, 0.45f), false, site.gameplayYard);
                    }

                    if (site.crystals) Crystals(site, bigs, back, highSide, site.gameplayYard ? oldCrystals : null);

                    // cột đá cũ (va chạm DaLon) đặt trùng các khối lớn nhất của bãi đá
                    if (site.gameplayYard)
                    {
                        bigs.Sort((a, b) => Bounds(b).size.y.CompareTo(Bounds(a).size.y));
                        for (int i = 0; i < dalon.Count; i++)
                        {
                            if (i >= bigs.Count) { dalon[i].gameObject.SetActive(false); continue; }
                            var rb = Bounds(bigs[i]);
                            dalon[i].SetPositionAndRotation(new Vector3(rb.center.x, rb.center.y, rb.center.z), Quaternion.Euler(0f, bigs[i].eulerAngles.y, 0f));
                            dalon[i].localScale = new Vector3(rb.size.x * 0.7f, rb.size.y, rb.size.z * 0.7f);
                        }
                    }
                }
            }

            /// <summary>Tinh thể mọc từ khe đá: một tinh thể chính nghiêng 5–15°, các tinh thể phụ nhỏ dần, nghiêng 10–35° toả từ cùng gốc.</summary>
            void Crystals(LayoutPlan.RockSite site, List<Transform> bigs, Vector2 back, float highSide, List<Transform> reuse)
            {
                float s = site.scale;
                // gốc tinh thể nằm ở khe giữa hai khối đá lớn, nhích ra phía trước một chút
                var rootP = bigs.Count > 1 ? Vector2.Lerp(XZ(bigs[0].position), XZ(bigs[1].position), Rand(0.35f, 0.55f)) - back * 0.5f * s
                          : bigs.Count > 0 ? XZ(bigs[0].position) - back * 0.9f * s : site.at;
                var main = Crystal(rootP, (site.gameplayYard ? 2.3f : 1.4f) * s, Rand(5f, 15f), back, Rand(0.05f, 0.15f));
                int n = site.gameplayYard ? 7 : 3 + _rng.Next(2);
                for (int i = 0; i < n; i++)
                {
                    var dir = Rotate(back, Rand(-150f, 150f) * Mathf.Deg2Rad);
                    float dist = Rand(0.5f, 2.2f) * s * (site.gameplayYard ? 1.3f : 1f);
                    float h = Mathf.Lerp(1.2f, 0.35f, dist / (2.6f * s)) * s * Rand(0.8f, 1.15f);
                    bool tipOnly = R01() < 0.3f;
                    Crystal(rootP + dir * dist, h, Rand(10f, 35f), dir, tipOnly ? Rand(0.45f, 0.6f) : Rand(0.08f, 0.2f));
                }
                // cụm tinh thể có sẵn của bãi đá: dời vào khe giữa các khối đá
                if (reuse != null)
                    for (int i = 0; i < reuse.Count; i++)
                    {
                        var t = reuse[i];
                        var anchor = bigs.Count > 0 ? XZ(bigs[(i * 2 + 1) % bigs.Count].position) : site.at;
                        var at = anchor + Rotate(back, Rand(-160f, 160f) * Mathf.Deg2Rad) * Rand(0.9f, 1.6f) * s;
                        if (!Free(at, 1.1f, 0f, true)) at = anchor;
                        t.SetPositionAndRotation(new Vector3(at.x, Ground(at) - 0.12f, at.y), Quaternion.Euler(270f + Rand(-6f, 6f), Rand(0f, 360f), 0f));
                        // giữ nguyên chỗ trong Dawn Landscape: gốc Layout bị xoá mỗi lần dựng lại
                        _crystals++;
                    }
            }

            GameObject Crystal(Vector2 at, float height, float tilt, Vector2 lean, float sink)
            {
                if (!Free(at, 0.9f, 0f, true)) return null;
                var go = Instance(Models + "SM_A01_08_Crystal_Single.fbx", _gRocks);
                if (go == null) return null;
                float yaw = Rand(0f, 360f);
                go.transform.rotation = Quaternion.Euler(270f, yaw, 0f);
                go.transform.localScale = Vector3.one * (height / Native(Models + "SM_A01_08_Crystal_Single.fbx"));
                // nghiêng theo hướng toả ra
                var axis = new Vector3(lean.y, 0f, -lean.x);
                go.transform.rotation = Quaternion.AngleAxis(tilt, axis) * go.transform.rotation;
                go.transform.position = new Vector3(at.x, Ground(at) - height * sink, at.y);
                _crystals++;
                return go;
            }

            GameObject Rock(Vector2 at, float height, string kind, float maxTilt, float sink, bool solid, bool yard)
            {
                float clearR = solid ? 1.4f : 0.6f;
                if (!Free(at, clearR, solid ? 0.35f : 0.05f, yard)) return null;
                string path = kind.StartsWith("PF_") ? Props + kind + ".prefab" : Models + kind + ".fbx";
                var go = Instance(path, _gRocks);
                if (go == null) return null;
                var baseRot = kind.StartsWith("PF_") ? Quaternion.identity : Quaternion.Euler(270f, 0f, 0f);
                go.transform.localScale = Vector3.one * (height / Native(path));
                go.transform.rotation = Quaternion.Euler(Rand(-maxTilt, maxTilt), Rand(0f, 360f), Rand(-maxTilt, maxTilt)) * baseRot;
                var b = Bounds(go.transform);
                var offset = go.transform.position - new Vector3(b.center.x, b.min.y, b.center.z);   // đặt tâm đáy đúng chỗ, vùi một phần
                go.transform.position = new Vector3(at.x, Ground(at) - b.size.y * sink, at.y) + offset;
                var col = go.GetComponent<Collider>();
                if (!solid) { if (col != null) col.enabled = false; }
                else if (col == null)
                {
                    var box = go.AddComponent<BoxCollider>();
                    var bb = Bounds(go.transform);
                    box.center = go.transform.InverseTransformPoint(bb.center);
                    box.size = go.transform.InverseTransformVector(bb.size * 0.8f);
                    box.size = new Vector3(Mathf.Abs(box.size.x), Mathf.Abs(box.size.y), Mathf.Abs(box.size.z));
                }
                go.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
                _rocks++;
                return go;
            }

            // ---------------- cây ----------------

            static readonly string[] Species = { "SM_ENV_01_Tree_Forked", "SM_ENV_03_Ancient_Oak", "SM_ENV_01_Tree_Leaning", "SM_ENV_02_Pine_Tall" };
            static readonly float[] SpeciesHeight = { 5.2f, 5.0f, 4.8f, 7.2f };   // sồi cổ thụ tán rất rộng: giữ thấp, điểm nhấn mới phóng to

            public void PlaceTrees()
            {
                foreach (var a in _p.accentTrees) if (TreeSpotOk(a)) Tree(a, 1, 1.3f);
                if (_p.treeClusters.Count > 0) { PlaceTreeClusters(); return; }

                var cands = new List<Vector2>();
                float lim = _p.radius + 1.8f;
                for (float x = -lim; x <= lim; x += 1.1f)
                    for (float z = -lim; z <= lim; z += 1.1f)
                    {
                        var c = new Vector2(x + Rand(-0.45f, 0.45f), z + Rand(-0.45f, 0.45f));
                        if (c.magnitude <= lim) cands.Add(c);
                    }
                for (int i = cands.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); var t = cands[i]; cands[i] = cands[j]; cands[j] = t; }

                foreach (var c in cands)
                {
                    if (_trees.Count >= _p.treeBudget) break;
                    float d = TreeDensity(c);
                    if (d <= 0.02f || R01() > Mathf.Pow(d, 1.25f)) continue;
                    float minD = Mathf.Lerp(5.6f, 3.1f, d);   // Poisson bán kính thay đổi: rừng dày thì sát nhau (vẫn không chồng tán)
                    if (_trees.Exists(t => (t.p - c).sqrMagnitude < minD * minD)) continue;
                    if (!TreeSpotOk(c)) continue;
                    Tree(c, PickSpecies(c), 1f);
                }
            }

            /// <summary>Cây theo cụm đã định: vị trí lệch ngẫu nhiên trong cụm, khoảng cách không đều, xen loài lá kim và tán tròn.</summary>
            void PlaceTreeClusters()
            {
                foreach (var cl in _p.treeClusters)
                {
                    int placed = 0;
                    for (int tries = 0; tries < 40 && placed < cl.count; tries++)
                    {
                        var c = cl.at + Rotate(Vector2.up, Rand(0f, 360f) * Mathf.Deg2Rad) * Mathf.Sqrt(R01()) * cl.radius;
                        float minD = Rand(2.6f, 3.6f);
                        if (_trees.Exists(t => (t.p - c).sqrMagnitude < minD * minD) || !TreeSpotOk(c)) continue;
                        Tree(c, PickSpecies(c), Rand(0.85f, 1.05f));
                        placed++;
                    }
                }
            }

            float TreeDensity(Vector2 c)
            {
                float r = c.magnitude;
                float n1 = Fbm(c.x * 0.055f + 31f, c.y * 0.055f - 7f), n2 = Fbm(c.x * 0.15f - 3f, c.y * 0.15f + 19f);
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_p.radius - 11f, _p.radius - 1f, r));
                // rìa chỉ dày hơn một chút; rừng chủ yếu theo nhiễu nên các cụm ăn sâu vào trong và rìa có khoảng hở
                float d = (n1 - 0.45f) * 2.6f + edge * 0.38f * (0.2f + n2) * (n1 > 0.4f ? 1f : 0.3f) + (n2 - 0.5f) * 0.8f;
                foreach (var h in _houses)   // cây bóng mát sau và bên hông nhà
                {
                    var q = c - h.c; float dist = q.magnitude;
                    if (dist > 3.5f && dist < 9f && Vector2.Dot(q.normalized, h.f) < 0.2f) d += 0.28f;
                }
                foreach (var m in _p.openMeadows) if ((c - new Vector2(m.x, m.y)).magnitude < m.z) d *= 0.18f;
                return Mathf.Clamp01(d);
            }

            bool TreeSpotOk(Vector2 c)
            {
                if (c.magnitude > _p.radius + 1.8f) return false;
                if (PathDist(c) < 1.1f) return false;
                if (!Free(c, 2.6f, 0f, false)) return false;
                if (InBlocker(c, 1.4f)) return false;
                foreach (var dr in _doors) { var q = c - dr.p; if (q.magnitude < 2.5f || (q.magnitude < 6f && Vector2.Dot(q.normalized, dr.f) > 0.55f)) return false; }
                foreach (var b in _bigRocks) if ((c - b.p).magnitude < b.r + 0.6f) return false;
                return true;
            }

            int PickSpecies(Vector2 c)
            {
                float edge = Mathf.InverseLerp(_p.radius - 9f, _p.radius, c.magnitude);
                float pine = 0.18f + edge * 0.4f + (c.y > 12f ? 0.15f : 0f);
                float roll = R01();
                int sp = roll < pine ? 3 : roll < pine + 0.08f ? 1 : roll < pine + 0.25f ? 2 : 0;
                // tránh hai cây cạnh nhau cùng loại
                foreach (var t in _trees)
                    if (t.species == sp && (t.p - c).sqrMagnitude < 25f) { sp = (sp + 1 + _rng.Next(3)) % 4; break; }
                return sp;
            }

            void Tree(Vector2 at, int sp, float extraScale)
            {
                string path = Models + Species[sp] + ".fbx";
                var go = Instance(path, _gTrees);
                if (go == null) return;
                float scale = SpeciesHeight[sp] / Native(path) * Rand(0.8f, 1.2f) * extraScale;
                go.transform.localScale = Vector3.one * scale;
                float tilt = Rand(0f, 4f), tdir = Rand(0f, 360f);
                go.transform.rotation = Quaternion.AngleAxis(tilt, Quaternion.Euler(0f, tdir, 0f) * Vector3.right) * Quaternion.Euler(270f, Rand(0f, 360f), 0f);
                go.transform.position = new Vector3(at.x, Ground(at) - 0.05f, at.y);
                // Trụ va chạm theo đúng thân + rễ của cây này (trước đây hộp 0,55 m cố định nên đi lấn vào rễ, vào thân cây sồi lớn).
                var (trunk, radius) = TrunkFootprint(go);
                var body = new GameObject(go.name + " body");
                body.transform.SetParent(go.transform.parent, false);
                body.transform.SetPositionAndRotation(new Vector3(trunk.x, go.transform.position.y + 1.5f, trunk.y), Quaternion.identity);
                var cap = body.AddComponent<CapsuleCollider>();
                cap.direction = 1; cap.radius = radius; cap.height = Mathf.Max(3f, radius * 2f);
                body.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
                // Cây sát mép bản đồ: trụ tròn làm nhân vật trượt vòng ra sau, kẹt trong khe giữa cây và vách.
                // Nối thêm một hộp từ thân cây ra tới vách ranh giới (như đá/bụi ở SolidifyProps).
                if (trunk.magnitude > _p.radius - 3f)
                {
                    var rim = trunk.normalized * (_p.radius + 2.8f);
                    float gy = go.transform.position.y + 0.9f;
                    var span = new Bounds(new Vector3(trunk.x, gy, trunk.y), new Vector3(radius * 2f, 1.8f, radius * 2f));
                    span.Encapsulate(new Bounds(new Vector3(rim.x, gy, rim.y), new Vector3(radius * 2f, 1.8f, radius * 2f)));
                    var bridge = new GameObject(go.name + " body (nối vách)");
                    bridge.transform.SetParent(go.transform.parent, false);
                    bridge.transform.SetPositionAndRotation(span.center, Quaternion.identity);
                    bridge.AddComponent<BoxCollider>().size = span.size;
                    bridge.layer = body.layer;
                }
                _trees.Add((at, sp));
            }

            /// <summary>
            /// Tâm và bán kính phần thân + rễ ở độ cao thân người (0,1–1,3 m trên gốc): lấy đỉnh mesh trong dải đó,
            /// bán kính = phân vị 80 % khoảng cách ngang tới tâm (bỏ vài rễ chìa xa), kẹp 0,3–1,5 m.
            /// </summary>
            static (Vector2, float) TrunkFootprint(GameObject tree)
            {
                float baseY = tree.transform.position.y;
                var pts = new List<Vector2>();
                foreach (var mf in tree.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    var m = mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var w = m.MultiplyPoint3x4(v);
                        float h = w.y - baseY;
                        if (h >= 0.1f && h <= 1.3f) pts.Add(new Vector2(w.x, w.z));
                    }
                }
                var root = XZ(tree.transform.position);
                if (pts.Count < 8) return (root, 0.3f);
                var c = Vector2.zero; foreach (var p in pts) c += p; c /= pts.Count;
                var d = new List<float>(pts.Count); foreach (var p in pts) d.Add((p - c).magnitude);
                d.Sort();
                return (c, Mathf.Clamp(d[(int)(d.Count * 0.8f)], 0.3f, 1.5f));
            }

            // ---------------- tầng thấp: bụi, hoa, nấm ----------------

            public void PlaceUnderstory()
            {
                // quanh gốc cây: không cây nào giống cây nào
                foreach (var t in _trees)
                {
                    float roll = R01();
                    if (roll < 0.35f) continue;
                    var dir = Rotate(Vector2.up, Rand(0f, 360f) * Mathf.Deg2Rad);
                    if (roll < 0.55f) Prop("PF_Bush", t.p + dir * Rand(1.1f, 1.8f), Rand(0.9f, 1.4f));
                    else if (roll < 0.72f) FlowerPatch(t.p + dir * Rand(1.2f, 2.2f), "PF_Daisy", 3 + _rng.Next(4), Rand(0.6f, 1.1f));
                    else if (roll < 0.86f) MushroomRing(t.p + dir * Rand(0.9f, 1.5f), 2 + _rng.Next(3));
                    else { Prop("PF_Bush", t.p + dir * 1.4f, Rand(0.8f, 1.1f)); Rock(t.p - dir * Rand(1f, 1.6f), Rand(0.25f, 0.45f), "PF_Rock", 14f, 0.25f, false, false); }
                }
                // ven đường: chỉ ở chỗ đường cong hoặc gần ngã rẽ, phía ngoài khúc cua, khoảng cách không đều
                float next = Rand(4f, 9f), walked = 0f;
                for (int i = 1; i < _samples.Count - 1; i++)
                {
                    walked += (_samples[i].p - _samples[i - 1].p).magnitude;
                    if (walked < next || _samples[i].tier == LayoutPlan.Tier.Trail) continue;
                    var bend = _samples[i + 1].t - _samples[i - 1].t;
                    var normal = new Vector2(_samples[i].t.y, -_samples[i].t.x);
                    float outer = Vector2.Dot(bend, normal) > 0f ? -1f : 1f;
                    var at = _samples[i].p + normal * outer * (_samples[i].hw + Rand(0.5f, 1.1f));
                    float roll = R01();
                    if (roll < 0.5f) FlowerPatch(at, "PF_Daisy", 2 + _rng.Next(4), 0.7f);
                    else if (roll < 0.75f) Rock(at, Rand(0.2f, 0.4f), "PF_Rock", 15f, 0.3f, false, false);
                    else Prop("PF_Bush", at + normal * outer * 0.5f, Rand(0.7f, 1.0f));
                    walked = 0f; next = Rand(5f, 12f);
                }
                // đồng cỏ thoáng: vài mảng hoa trắng to nhỏ khác nhau
                foreach (var m in _p.openMeadows)
                    for (int k = 0; k < 3; k++)
                    {
                        var at = new Vector2(m.x, m.y) + Rotate(Vector2.up, Rand(0f, 360f) * Mathf.Deg2Rad) * Rand(0.5f, m.z * 0.8f);
                        FlowerPatch(at, "PF_Daisy", 4 + _rng.Next(9), Rand(0.8f, 2.0f));
                    }
                // rìa bản đồ: bụi lấp chỗ trống giữa các cụm cây, nhiều lớp
                for (float a = 0f; a < 360f; a += Rand(5f, 13f))
                {
                    var dir = Rotate(Vector2.up, a * Mathf.Deg2Rad);
                    var at = dir * (_p.radius + Rand(-1.5f, 2.2f));
                    if (_trees.Exists(t => (t.p - at).sqrMagnitude < 6f) || R01() < 0.35f) continue;
                    if (R01() < 0.75f) Prop("PF_Bush", at, Rand(1.0f, 1.6f)); else Rock(at, Rand(0.5f, 0.9f), "PF_Boulder", 8f, 0.25f, false, false);
                }
            }

            void FlowerPatch(Vector2 center, string kind, int count, float radius)
            {
                for (int i = 0; i < count; i++)
                {
                    var off = Rotate(Vector2.up, Rand(0f, 360f) * Mathf.Deg2Rad) * Mathf.Sqrt(R01()) * radius;
                    Prop(kind, center + off, Rand(0.35f, 0.62f), 0.15f);
                }
            }

            void MushroomRing(Vector2 center, int count)
            {
                for (int i = 0; i < count; i++) Prop("PF_Mushroom", center + Rotate(Vector2.up, Rand(0f, 360f) * Mathf.Deg2Rad) * Rand(0f, 0.6f), Rand(1.0f, 1.9f), 0.2f);
            }

            GameObject Prop(string kind, Vector2 at, float scale, float clearR = 0.5f, Transform parent = null)
            {
                if (PathDist(at) < 0.15f || !Free(at, clearR + 0.3f, 0f, false) || InBlocker(at, 0.1f)) return null;
                if (at.magnitude > _p.radius + 3f) return null;
                string path = kind.StartsWith("PF_") ? Props + kind + ".prefab" : Models + kind + ".fbx";
                var go = Instance(path, parent != null ? parent : _gFlora);
                if (go == null) return null;
                go.transform.localScale = Vector3.one * scale;
                var baseRot = kind.StartsWith("PF_") ? Quaternion.identity : Quaternion.Euler(270f, 0f, 0f);
                go.transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f) * baseRot;
                go.transform.position = new Vector3(at.x, Ground(at) - 0.02f, at.y);
                var col = go.GetComponent<Collider>();
                if (col != null && kind != "PF_Bush") col.enabled = false;
                _flora++;
                return go;
            }

            // ---------------- sân nhà ----------------

            public void DecorateYards()
            {
                foreach (var h in _houses)
                {
                    var f = h.f; var r = new Vector2(f.y, -f.x);
                    float mirror = h.kit >= 5 ? -1f : 1f; r *= mirror;
                    float hw = h.size.x * 0.5f, hd = h.size.y * 0.5f;
                    Vector2 P(float side, float fwd) => h.c + r * side + f * fwd;
                    switch (h.kit % 5)
                    {
                        case 0:
                            Fence(P(-hw - 0.3f, hd + 0.2f), f, 2);
                            FlowerPatch(P(hw * 0.55f, hd + 0.8f), "PF_Daisy", 5, 0.6f);
                            Yard("PF_Bush", P(-hw - 0.6f, -hd * 0.4f), 1.1f);
                            break;
                        case 1:
                            Yard("PF_Bush", P(hw * 0.6f, hd + 0.5f), 0.9f);
                            Yard("SM_ENV_04_Bush_Daisies", P(-hw * 0.75f, hd + 0.7f), 0f);
                            FlowerPatch(P(hw + 0.8f, 0f), "PF_Tulip", 4, 0.5f);
                            YardTree(P(hw + 1.8f, -hd - 1.5f), 0, 0.62f);
                            break;
                        case 2:
                            Yard("SM_ENV_04_Bush_Daisies", P(hw * 0.5f, hd + 0.6f), 0f);
                            MushroomRing(P(-hw - 0.7f, -hd - 0.5f), 3);
                            Rock(P(-hw * 0.2f - 1.4f, hd + 1.4f), 0.35f, "PF_Rock", 12f, 0.25f, false, false);
                            Fence(P(hw + 0.4f, hd * 0.3f), r, 1);
                            break;
                        case 3:
                            FlowerPatch(P(-hw * 0.6f, hd + 1.4f), "PF_Daisy", 8, 1.0f);
                            Rock(P(hw + 0.6f, hd + 0.4f), 0.55f, "PF_Boulder", 6f, 0.25f, false, false);
                            Yard("PF_Bush", P(0.4f, -hd - 0.8f), 1.3f);
                            YardTree(P(-hw - 1.5f, -hd - 1.2f), 3, 0.55f);
                            break;
                        default:
                            Fence(P(hw + 0.3f, -hd), f, 2);
                            FlowerPatch(P(-hw * 0.7f, hd + 0.9f), "PF_Tulip", 5, 0.6f);
                            Yard("PF_Bush", P(-hw - 0.5f, hd * 0.2f), 1.0f);
                            Yard("PF_Bush", P(-hw - 0.6f, -hd * 0.6f), 0.8f);
                            break;
                    }
                }
            }

            void YardTree(Vector2 at, int sp, float scale)
            {
                if (PathDist(at) > 1.0f && !InBlocker(at, 0.8f) && Free(at, 2.2f, 0f, false)) { Tree(at, sp, scale); _yardItems++; }
            }

            void Yard(string kind, Vector2 at, float scale)
            {
                if (kind.StartsWith("SM_"))
                {
                    if (PathDist(at) < 0.2f || !Free(at, 0.5f, 0f, false)) return;
                    var go = Instance(Models + kind + ".fbx", _gYards);
                    if (go == null) return;
                    float s = 0.75f / Native(Models + kind + ".fbx");
                    go.transform.localScale = Vector3.one * s * Rand(0.9f, 1.15f);
                    go.transform.rotation = Quaternion.Euler(270f, Rand(0f, 360f), 0f);
                    go.transform.position = new Vector3(at.x, Ground(at) - 0.03f, at.y);
                    _yardItems++;
                }
                else if (Prop(kind, at, scale * Rand(0.9f, 1.1f), 0.4f, _gYards) != null) _yardItems++;
            }

            /// <summary>Hàng rào ngắn n đoạn, chạy theo hướng dir từ điểm start.</summary>
            void Fence(Vector2 start, Vector2 dir, int n)
            {
                string path = Models + "SM_ENV_12_Fence_Straight.fbx";
                var proto = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (proto == null) return;
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + 90f;
                float len = 1.5f;
                for (int i = 0; i < n; i++)
                {
                    var at = start + dir * (len * (i + 0.5f));
                    if (PathDist(at) < 0.3f || !Free(at, 0.6f, 0f, false)) continue;
                    var go = Instance(path, _gYards);
                    go.transform.rotation = Quaternion.Euler(270f, yaw + Rand(-4f, 4f), 0f);
                    go.transform.localScale = Vector3.one;
                    var b = Bounds(go.transform);
                    float s = len / Mathf.Max(b.size.x, b.size.z);
                    go.transform.localScale = Vector3.one * s;
                    go.transform.position = new Vector3(at.x, Ground(at) - 0.03f, at.y);
                    _yardItems++;
                }
            }

            // ---------------- va chạm ----------------

            /// <summary>
            /// Đá, bụi, hàng rào, tinh thể cao từ ~0,45 m trở lên đều chắn nhân vật. Hộp va chạm cao tối thiểu 1,8 m để không
            /// leo lên được (tránh lọt ra ngoài vùng chơi), đặt thẳng trục, nhỏ hơn hình một chút cho dễ đi sát.
            /// Hoa, nấm, đá vụn thấp vẫn đi xuyên được.
            /// </summary>
            public void SolidifyProps()
            {
                RefitBuildingBodies();
                var holder = new GameObject("Va chạm").transform;
                holder.SetParent(_root, false);
                foreach (var g in new[] { _gRocks, _gFlora, _gYards })
                    foreach (Transform t in g)
                    {
                        string n = t.name;
                        if (n.StartsWith("PF_Daisy") || n.StartsWith("PF_Tulip") || n.StartsWith("PF_Mushroom") || n.StartsWith("PF_Grass")) continue;
                        var b = Bounds(t);
                        float ground = Ground(XZ(b.center));
                        float above = b.max.y - ground;
                        if (above < 0.3f || Mathf.Max(b.size.x, b.size.z) < 0.35f) continue;
                        foreach (var col in t.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                        if (XZ(b.center).magnitude > _p.radius + 2.6f) continue;   // đã nằm trong vách ranh giới
                        float h = Mathf.Max(above + 0.2f, 1.8f);   // cao hơn đầu nhân vật: không leo lên được
                        var center = new Vector3(b.center.x, ground + h * 0.5f, b.center.z);
                        var size = new Vector3(Mathf.Max(0.3f, b.size.x * 0.75f), h, Mathf.Max(0.3f, b.size.z * 0.75f));
                        // gần mép bản đồ: kéo hộp ra tới vách ranh giới để không còn dải hẹp phía sau vật
                        var flat = XZ(center);
                        if (flat.magnitude > _p.radius - 3f)
                        {
                            var rim = flat.normalized * (_p.radius + 2.8f);
                            var merged = new Bounds(center, size);
                            merged.Encapsulate(new Bounds(new Vector3(rim.x, center.y, rim.y), size));
                            center = merged.center; size = merged.size;
                        }
                        Body(holder, n + " body", center, size, t);
                    }
                // Kệ sách ngoài trời trong Dawn Landscape.
                foreach (Transform t in _art)
                {
                    if (!t.name.StartsWith("SM_INT_01_Bookshelf") || Locked(t) || HasSolid(t)) continue;
                    var b = Bounds(t);
                    Body(holder, t.name + " body", new Vector3(b.center.x, b.min.y + 1f, b.center.z), new Vector3(b.size.x * 0.85f, 2f, b.size.z * 0.85f), t);
                }
                // Đồ nhiệm vụ đặt trong Sites/Story (bàn mẫu, hộp công tắc…) chỉ có vùng tương tác, chưa chắn người.
                foreach (var root in new[] { _sites, _story })
                {
                    if (root == null) continue;
                    foreach (Transform t in root)
                    {
                        if (Locked(t) || HasSolid(t) || t.gameObject.layer == LayerMask.NameToLayer(GameLayers.Npc)) continue;
                        string n = t.name;
                        if (n.Contains("Door") || n.StartsWith("CandMarker") || n.StartsWith("Pickup") || n.StartsWith("Portal") || n.StartsWith("Gate") || n == "Machine" || n == "TeleportRing" || n == "LaunchLever") continue;
                        if (t.GetComponent<SevenDays.Presentation.Interaction.PickupPoint>() != null) continue;
                        var rs = t.GetComponentsInChildren<Renderer>();
                        if (rs.Length == 0) continue;
                        var b = rs[0].bounds; foreach (var r in rs) if (r.enabled) b.Encapsulate(r.bounds);
                        if (b.size.y < 0.3f || Mathf.Max(b.size.x, b.size.z) < 0.3f || Mathf.Max(b.size.x, b.size.z) > 6f) continue;
                        float h = Mathf.Max(b.size.y, 1.2f);
                        Body(holder, n + " body", new Vector3(b.center.x, b.min.y + h * 0.5f, b.center.z), new Vector3(b.size.x * 0.9f, h, b.size.z * 0.9f), t);
                    }
                }
                Debug.Log($"[Layout] {_p.area}: {holder.childCount} vật có va chạm mới, {_gapSkips} hộp được nới để lấp khe hẹp");
            }

            /// <summary>
            /// Nhà, tháp đồng hồ… có sẵn hộp "&lt;tên&gt; body" cỡ cố định, hẹp hơn tường thật 0,4–0,6 m nên nhân vật lấn vào tường.
            /// Nới hộp (chỉ nới, không thu) cho phủ tường ở độ cao 0,7–1,6 m, đo trong hệ trục của hộp; bỏ bậc thềm thấp để cửa vẫn tới được.
            /// </summary>
            void RefitBuildingBodies()
            {
                int fitted = 0;
                foreach (Transform body in _art)
                {
                    if (!body.name.EndsWith(" body") || Locked(body) || !body.TryGetComponent(out BoxCollider box)) continue;
                    string modelName = body.name.Substring(0, body.name.Length - 5);
                    Transform model = null; float best = 36f;
                    foreach (Transform t in _art)
                    {
                        if (t.name != modelName) continue;
                        float d = (XZ(t.position) - XZ(body.position)).sqrMagnitude;
                        if (d < best) { best = d; model = t; }
                    }
                    if (model == null) continue;
                    var toLocal = body.worldToLocalMatrix;
                    var xs = new List<float>(); var zs = new List<float>();
                    foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null || mf.name.Contains("Distance")) continue;
                        var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled) continue;
                        var m = mf.transform.localToWorldMatrix;
                        foreach (var v in mf.sharedMesh.vertices)
                        {
                            var w = m.MultiplyPoint3x4(v);
                            float h = w.y - model.position.y;
                            if (h < 0.7f || h > 1.6f) continue;
                            var l = toLocal.MultiplyPoint3x4(w);
                            xs.Add(l.x); zs.Add(l.z);
                        }
                    }
                    if (xs.Count < 20) continue;
                    xs.Sort(); zs.Sort();
                    float P(List<float> a, float q) => a[Mathf.Clamp((int)(a.Count * q), 0, a.Count - 1)];
                    var lo = new Vector2(P(xs, 0.03f), P(zs, 0.03f)); var hi = new Vector2(P(xs, 0.97f), P(zs, 0.97f));
                    Vector3 min = box.center - box.size * 0.5f, max = box.center + box.size * 0.5f;
                    var nmin = new Vector3(Mathf.Min(min.x, lo.x), min.y, Mathf.Min(min.z, lo.y));
                    var nmax = new Vector3(Mathf.Max(max.x, hi.x), max.y, Mathf.Max(max.z, hi.y));
                    if ((nmin - min).sqrMagnitude + (nmax - max).sqrMagnitude < 0.0025f) continue;
                    box.center = (nmin + nmax) * 0.5f; box.size = nmax - nmin;
                    fitted++;
                }
                if (fitted > 0) Debug.Log($"[Layout] {_p.area}: nới {fitted} hộp va chạm công trình cho khớp tường thật.");
            }

            static bool HasSolid(Transform t)
            {
                foreach (var c in t.GetComponentsInChildren<Collider>()) if (!c.isTrigger && c.enabled) return true;
                return false;
            }

            /// <summary>
            /// Tạo hộp va chạm thẳng trục. Nếu hộp để lại khe hẹp (0–0,8 m) với vật rắn bên cạnh thì nới cạnh đó ra chạm hẳn vào vật kia:
            /// nhân vật không lách vào khe được, còn vật thì vẫn chắn (không để đi xuyên).
            /// </summary>
            void Body(Transform holder, string name, Vector3 center, Vector3 size, Transform self)
            {
                var box = new Bounds(center, size);
                for (int k = 0; k < 5; k++)
                {
                    var gap = NarrowGap(box.center, box.extents, self);
                    if (gap == null) break;
                    var gb = gap.bounds; Vector3 min = box.min, max = box.max;
                    if (max.x < gb.min.x) max.x = gb.min.x + 0.05f; else if (min.x > gb.max.x) min.x = gb.max.x - 0.05f;
                    if (max.z < gb.min.z) max.z = gb.min.z + 0.05f; else if (min.z > gb.max.z) min.z = gb.max.z - 0.05f;
                    if (min == box.min && max == box.max) break;
                    box.SetMinMax(min, max);
                    _gapSkips++;
                }
                var go = new GameObject(name);
                go.transform.SetParent(holder, false);
                go.transform.position = box.center;
                go.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
                go.AddComponent<BoxCollider>().size = box.size;
                Physics.SyncTransforms();
            }

            int _gapSkips;

            /// <summary>
            /// Hộp mới có để lại khe 0–0,8 m với vật rắn khác không (nhân vật lách vào được nhưng kẹt, ra khỏi vùng đi lại bình thường).
            /// Vật chồng hẳn lên vật khác thì không tính là khe.
            /// </summary>
            Collider NarrowGap(Vector3 center, Vector3 half, Transform self)
            {
                var near = Physics.OverlapBox(center, half + new Vector3(0.8f, 0f, 0.8f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                foreach (var c in near)
                {
                    if (!c.enabled || c.transform.IsChildOf(self) || c == _floor) continue;
                    var cb = c.bounds;
                    if (cb.size.x > 30f || cb.size.z > 30f || cb.max.y < 0.3f) continue;   // mặt đất, đồng cỏ
                    var mine = new Bounds(center, half * 2f);
                    if (!mine.Intersects(cb)) return c;
                }
                return null;
            }

            // ---------------- biển chỉ đường ----------------

            /// <summary>
            /// Một cột gỗ, mỗi bảng là mũi tên chỉ thẳng về đích (mặt trước mũi tên phải, mặt sau mũi tên trái để cả hai phía
            /// đều đọc xuôi). Cỡ bảng vừa với Casper, đặt lệch bên đường nên không chắn lối hay che cỗ máy.
            /// </summary>
            void BuildSignpost(Material wood)
            {
                var sp = _p.signpost;
                var root = new GameObject("Cột chỉ đường").transform;
                root.SetParent(_gSigns, false);
                root.position = new Vector3(sp.at.x, Ground(sp.at), sp.at.y);
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "Cọc"; post.transform.SetParent(root, false);
                post.transform.localPosition = new Vector3(0f, 0.95f, 0f); post.transform.localScale = new Vector3(0.12f, 1.9f, 0.12f);
                post.transform.localRotation = Quaternion.Euler(0f, Rand(0f, 90f), Rand(-1.5f, 1.5f));
                if (wood != null) post.GetComponent<MeshRenderer>().sharedMaterial = wood;
                post.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.name = "Mũ cọc"; cap.transform.SetParent(root, false);
                cap.transform.localPosition = new Vector3(0f, 1.93f, 0f); cap.transform.localScale = new Vector3(0.18f, 0.06f, 0.18f);
                if (wood != null) cap.GetComponent<MeshRenderer>().sharedMaterial = wood;
                const float len = 0.95f, high = 0.2f;
                for (int i = 0; i < sp.boards.Count; i++)
                {
                    var (key, target) = sp.boards[i];
                    var d = (target - sp.at).normalized;
                    var r = new Vector3(d.x, 0f, d.y);
                    var f = Vector3.Cross(r, Vector3.up);   // transform.right của bảng = hướng mũi tên
                    float y = 1.72f - i * 0.25f;
                    for (int side = 0; side < 2; side++)
                    {
                        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        Object.DestroyImmediate(q.GetComponent<Collider>());
                        q.name = key + (side == 0 ? " (mặt trước)" : " (mặt sau)");
                        q.transform.SetParent(root, false);
                        q.transform.position = root.position + Vector3.up * y + r * (len * 0.5f + 0.07f) + (side == 0 ? -f : f) * 0.012f;
                        q.transform.rotation = Quaternion.LookRotation(side == 0 ? f : -f, Vector3.up) * Quaternion.Euler(0f, 0f, Rand(-2f, 2f));
                        q.transform.localScale = new Vector3(len, high, 1f);
                        q.GetComponent<MeshRenderer>().sharedMaterial = SignMaterial("Arrow_" + key + (side == 0 ? "_R" : "_L"));
                    }
                }
                FlowerPatch(sp.at + new Vector2(0.5f, -0.4f), "PF_Daisy", 4, 0.45f);
                _signs++;
            }

            /// <summary>Đạo cụ dùng lại model có sẵn quanh khu làm việc (đống vật liệu, đá); có va chạm qua SolidifyProps.</summary>
            public void PlaceProps()
            {
                foreach (var pr in _p.props)
                {
                    string path = pr.model.StartsWith("PF_") ? Props + pr.model + ".prefab" : Models + pr.model + ".fbx";
                    var go = Instance(path, _gYards);
                    if (go == null) continue;
                    var baseRot = pr.model.StartsWith("PF_") ? Quaternion.identity : Quaternion.Euler(270f, 0f, 0f);
                    go.transform.localScale = Vector3.one * pr.scale;
                    go.transform.rotation = Quaternion.Euler(0f, pr.yaw, 0f) * baseRot;
                    go.transform.position = new Vector3(pr.at.x, 0f, pr.at.y);
                    var b = Bounds(go.transform);
                    go.transform.position += Vector3.up * (Ground(pr.at) - b.min.y - 0.03f);
                    _yardItems++;
                }
            }

            public void PlaceSigns()
            {
                var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/DawnLandscape/SM_ENV_12_Fence_Straight.mat");
                if (_p.signpost != null) BuildSignpost(wood);
                foreach (var s in _p.signs)
                {
                    var at = s.at;
                    for (int k = 0; k < 6 && PathDist(at) < 0.25f; k++) at += Vector2.Perpendicular((s.lookFrom - at).normalized) * 0.3f;   // đẩy ra mép đường
                    var root = new GameObject("Biển " + s.texture.Replace("Sign_", "")).transform;
                    root.SetParent(_gSigns, false);
                    var face = (s.lookFrom - at).normalized;
                    float yaw = Mathf.Atan2(face.x, face.y) * Mathf.Rad2Deg + Rand(-8f, 8f);
                    root.SetPositionAndRotation(new Vector3(at.x, Ground(at), at.y), Quaternion.Euler(0f, yaw, Rand(-2f, 2f)));
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    post.name = "Cọc"; post.transform.SetParent(root, false);
                    post.transform.localPosition = new Vector3(0f, 0.85f, 0f); post.transform.localScale = new Vector3(0.13f, 1.7f, 0.13f);
                    if (wood != null) post.GetComponent<MeshRenderer>().sharedMaterial = wood;
                    post.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
                    var mat = SignMaterial(s.texture);
                    for (int side = 0; side < 2; side++)
                    {
                        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        Object.DestroyImmediate(q.GetComponent<Collider>());
                        q.name = side == 0 ? "Mặt trước" : "Mặt sau";
                        q.transform.SetParent(root, false);
                        q.transform.localPosition = new Vector3(0.45f, 1.45f, side == 0 ? 0.075f : 0.08f);
                        q.transform.localRotation = Quaternion.Euler(0f, side == 0 ? 180f : 0f, 0f);
                        q.transform.localScale = new Vector3(1.9f, 0.44f, 1f);   // to, đọc được từ xa
                        q.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    }
                    FlowerPatch(at + Rotate(face, 1.2f) * 0.7f, "PF_Daisy", 3, 0.4f);
                    _signs++;
                }
            }

            static Material SignMaterial(string texture)
            {
                const string folder = "Assets/_Project/Materials/Signs";
                GreyboxKit.EnsureFolder(folder);
                string path = folder + "/MAT_" + texture + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, path); }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/UI/11_FX/" + texture + ".png");
                mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.5f); mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Cull", 2f);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            // ---------------- cỏ ----------------

            /// <summary>Xác suất giữ một lá cỏ: thưa gần đường, cửa nhà, quảng trường và điểm tương tác.</summary>
            public float GrassKeep(Vector3 p3)
            {
                var p = XZ(p3);
                float k = 1f;
                float d = PathDist(p);
                if (d < 1.0f) k *= 0.18f; else if (d < 2.4f) k *= Mathf.Lerp(0.35f, 1f, (d - 1f) / 1.4f);
                foreach (var dr in _doors) if ((p - dr.p).sqrMagnitude < 6f) k *= 0.2f;
                foreach (var c in _p.clear) if ((p - new Vector2(c.x, c.y)).magnitude < c.z) k *= 0.35f;
                foreach (var i in _interact) if ((p - i).sqrMagnitude < 2.5f) return 0f;
                return k;
            }

            // ---------------- tiện ích ----------------

            bool Free(Vector2 p, float interactClear, float pathClear, bool yard)
            {
                if (PathDist(p) < pathClear) return false;
                foreach (var i in _interact) if ((p - i).sqrMagnitude < interactClear * interactClear) return false;
                foreach (var c in _p.clear) if ((p - new Vector2(c.x, c.y)).magnitude < c.z) return false;
                foreach (var cr in _p.corridors) if (SegDist(p, new Vector2(cr.x, cr.y), new Vector2(cr.z, cr.w)) < (yard ? 0.5f : 3.2f)) return false;
                if (!yard && InBlocker(p, 0.4f)) return false;
                return true;
            }

            static float SegDist(Vector2 p, Vector2 a, Vector2 b)
            {
                var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                return (p - (a + ab * t)).magnitude;
            }

            float Ground(Vector2 p)
            {
                if (_floor != null && _floor.Raycast(new Ray(new Vector3(p.x, 60f, p.y), Vector3.down), out var hit, 120f)) return hit.point.y;
                return _meadow != null ? _meadow.Height(p) : 0f;
            }

            float GroundMin(Vector2 c, Vector2 h, float yaw)
            {
                float m = Ground(c);
                var f = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)); var r = new Vector2(f.y, -f.x);
                foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f }) m = Mathf.Min(m, Ground(c + r * h.x * sx + f * h.y * sz));
                return m;
            }

            GameObject Instance(string path, Transform parent)
            {
                var proto = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (proto == null) { Debug.LogWarning("[Layout] Thiếu " + path); return null; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(proto, parent);
                go.isStatic = true;
                if (path.StartsWith(Models))   // vật liệu có texture như bản đặt tay (FBX nhập vào không kèm texture)
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/DawnLandscape/" + System.IO.Path.GetFileNameWithoutExtension(path) + ".mat");
                    if (mat != null) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                    LightMeshes.Apply(go);
                }
                return go;
            }

            /// <summary>Chiều cao của mô hình ở tỉ lệ 1 (đứng thẳng như khi đặt).</summary>
            float Native(string path)
            {
                if (_nativeHeight.TryGetValue(path, out var h)) return h;
                var go = Instance(path, null);
                if (go == null) return 1f;
                if (!path.StartsWith(Props)) go.transform.rotation = Quaternion.Euler(270f, 0f, 0f);
                h = Mathf.Max(0.01f, Bounds(go.transform).size.y);
                Object.DestroyImmediate(go);
                _nativeHeight[path] = h;
                return h;
            }

            string Pick(params string[] options) => options[_rng.Next(options.Length)];

            static Bounds Bounds(Transform t)
            {
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }

            static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
            static Vector2 Rotate(Vector2 v, float rad) => new Vector2(v.x * Mathf.Cos(rad) - v.y * Mathf.Sin(rad), v.x * Mathf.Sin(rad) + v.y * Mathf.Cos(rad));

            static float Fbm(float x, float y)
            {
                float s = 0f, a = 0.5f, f = 1f, n = 0f;
                for (int i = 0; i < 3; i++) { s += a * Mathf.PerlinNoise(x * f + 17.1f * i, y * f - 9.3f * i); n += a; a *= 0.5f; f *= 2.03f; }
                return s / n;
            }

            public string Report() =>
                $"{_p.paths.Count} đường + {_trails.Count} mòn ra cửa, {_houses.Count} nhà, {_trees.Count} cây, {_rocks} đá, {_crystals} tinh thể, {_flora} bụi/hoa/nấm, {_yardItems} đồ sân nhà, {_signs} biển.";
        }

        // =====================================================================

        /// <summary>Lưới nền cỏ dạng ô vuông có màu đỉnh: tô đường/đất và lấy độ cao.</summary>
        sealed class Meadow
        {
            Mesh _mesh; public Vector3[] World; public Color[] Colors; int _n; float _x0, _z0, _step;

            public static Meadow Find(Transform art)
            {
                foreach (Transform t in art)
                {
                    if (!t.name.ToLowerInvariant().Contains("meadow")) continue;
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var m = mf.sharedMesh; int n = Mathf.RoundToInt(Mathf.Sqrt(m.vertexCount));
                    if (n * n != m.vertexCount || m.colors.Length != m.vertexCount) continue;
                    var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] = t.TransformPoint(v[i]);
                    return new Meadow { _mesh = m, World = v, Colors = m.colors, _n = n, _x0 = v[0].x, _z0 = v[0].z, _step = v[1].x - v[0].x };
                }
                return null;
            }

            public float Height(Vector2 p)
            {
                int ix = Mathf.Clamp(Mathf.RoundToInt((p.x - _x0) / _step), 0, _n - 1), iz = Mathf.Clamp(Mathf.RoundToInt((p.y - _z0) / _step), 0, _n - 1);
                return World[iz * _n + ix].y;
            }

            public void Apply(Color[] colors)
            {
                _mesh.colors = colors;
                EditorUtility.SetDirty(_mesh);
            }
        }
    }
}
