using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using SevenDays.Presentation.Player;
using SevenDays.Presentation.Repair;
using SevenDays.Presentation.World;
using UnityEngine;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Dải mũi tên vàng chạy trên mặt đất từ người chơi tới đích của nhiệm vụ hiện tại, kèm một mũi tên lớn chỉ xuống ngay trên đích.
    /// Đích ở khu khác thì dẫn tới cổng dịch chuyển. Đường đi do <see cref="GroundRoute"/> tìm nên vòng qua nhà và cây.
    /// Chỉ dẫn tới ba bộ phận cần kiểm tra lúc đầu, lần đầu gặp mỗi nhân vật và lần đầu dịch chuyển (<see cref="FirstTimeGuide"/>).
    /// Riêng quyển nhật ký ở đoạn mở đầu: đi lần lượt qua các điểm con "GuidePoint…" của nhật ký (chân bậc thang, lối giữa sàn máy) để không chỉ xuyên lan can.
    /// </summary>
    public sealed class GuidePath : MonoBehaviour
    {
        const int Count = 28;
        const float Spacing = 0.85f, Speed = 0.9f, Lift = 0.06f, Start0 = 0.7f, Reach = 0.7f, OnPath = 1.1f;

        SpriteRenderer[] _arrows;
        readonly System.Collections.Generic.List<Transform> _points = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<Vector3> _route = new System.Collections.Generic.List<Vector3>();
        Transform _target, _player;
        GameStateStack _state; TimeManager _time; WorldState _world; IAreaService _areas;
        Sprite _sprite;
        KnowledgeState _know; Inventory _inv; SpriteRenderer _marker;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null || !s.TryGet(out _state) || !s.TryGet(out _time) || !s.TryGet(out _world)) { enabled = false; return; }
            var texture = Resources.Load<Texture2D>("UI/GuideArrow");
            if (texture == null) { enabled = false; return; }
            _sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(.5f, .5f), texture.width / 0.62f);
            _arrows = new SpriteRenderer[Count];
            for (int i = 0; i < Count; i++)
            {
                var go = new GameObject("GuideArrow");
                go.transform.SetParent(transform, false);
                _arrows[i] = go.AddComponent<SpriteRenderer>();
                _arrows[i].sprite = _sprite;
                _arrows[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _arrows[i].enabled = false;
            }
            var mark = new GameObject("GuideMarker");
            mark.transform.SetParent(transform, false);
            _marker = mark.AddComponent<SpriteRenderer>();
            _marker.sprite = _sprite;
            _marker.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _marker.enabled = false;
        }

        void OnDestroy() { if (_sprite != null) Destroy(_sprite); }

        /// <summary>Chỉ dẫn đường khi đã xem cảnh mở đầu mà chưa đọc nhật ký.</summary>
        public static bool Needed(TimeManager t, WorldState w)
            => PrologueRules.IsActive(true, t, w) && w.IsSet(PrologueRules.OpeningSeen) && !w.IsSet(StoryFlags.DiaryRead);

        void LateUpdate()
        {
            if (_arrows == null) return;
            _marker.enabled = false;
            if (_state.Current != GameState.Playing) { NoteUse(); Hide(0); return; }
            if (!Needed(_time, _world)) { FollowGoal(); return; }
            if (!Find()) { Hide(0); return; }

            // Đoạn đường cố định gần người chơi nhất: đang ở trên đó thì đi tiếp tới đầu kia, còn xa thì tới điểm đầu tiên.
            Vector3 me = Flat(_player.position);
            int next = 0; float best = OnPath * OnPath;
            for (int i = 0; i + 1 < _points.Count; i++)
            {
                Vector3 p0 = Flat(_points[i].position), p1 = Flat(_points[i + 1].position), seg = p1 - p0;
                float t = Mathf.Clamp01(Vector3.Dot(me - p0, seg) / Mathf.Max(0.01f, seg.sqrMagnitude));
                float d2 = (p0 + seg * t - me).sqrMagnitude;
                if (d2 < best) { best = d2; next = i + 1; }
            }
            _route.Clear(); _route.Add(me);
            for (int i = next; i < _points.Count; i++) _route.Add(Flat(_points[i].position));
            DrawRoute(Reach);
        }

        void DrawRoute(float reach)
        {
            float total = 0f;
            for (int i = 1; i < _route.Count; i++) total += (_route[i] - _route[i - 1]).magnitude;

            int used = 0;
            for (float d = Start0 + Mathf.Repeat(Time.time * Speed, Spacing); d < total - reach && used < Count; d += Spacing)
            {
                float left = d; int k = 1;
                while (k < _route.Count - 1 && left > (_route[k] - _route[k - 1]).magnitude) { left -= (_route[k] - _route[k - 1]).magnitude; k++; }
                Vector3 dir = (_route[k] - _route[k - 1]).normalized, p = _route[k - 1] + dir * left;
                p.y = Ground(p) + Lift;
                var arrow = _arrows[used++];
                arrow.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.down, dir));
                float fade = Mathf.Clamp01((d - Start0) / 0.6f) * Mathf.Clamp01((total - reach - d) / 0.6f + 0.25f);
                arrow.color = new Color(1f, 1f, 1f, 0.95f * fade);
                arrow.enabled = true;
            }
            Hide(used);
        }

        // ---------- đích của nhiệm vụ hiện tại ----------

        const float GoalReach = 1.3f, Strayed = 1.6f, RetryAfter = 1.5f, Nearby = 3.5f;
        const int SearchPerFrame = 160;

        readonly GroundRoute _finder = new GroundRoute();
        readonly System.Collections.Generic.List<Vector3> _path = new System.Collections.Generic.List<Vector3>();
        Transform _goal; string _goalKey = "", _goalTarget = ""; Vector3 _pathEnd; float _nextResolve, _nextRoute;

        void FollowGoal()
        {
            if (_world.IsSet(StoryFlags.Practice) || PrologueRules.IsActive(true, _time, _world) && !_world.IsSet(StoryFlags.DiaryRead)
                || !Resolve()) { Hide(0); return; }

            Vector3 me = Flat(_player.position), end = Flat(_goal.position);
            float away = (end - me).magnitude;
            bool routed = _path.Count >= 2 && (_pathEnd - end).sqrMagnitude <= 1f;
            if (away < GoalReach + 0.4f || routed && away < Nearby && (_path[_path.Count - 1] - me).magnitude < 0.6f) MarkArrived();
            if (_arrived)
            {
                // Đã tới nơi: chỉ còn mũi tên trên đích, đi khỏi đó thì tắt hẳn.
                Hide(0);
                if (away < Nearby) DrawMarker(); else { _goal = null; _arrived = false; }
                return;
            }
            DrawMarker();

            bool moved = (_pathEnd - end).sqrMagnitude > 1f;
            int next = 1; float best = float.MaxValue;
            for (int i = 0; i + 1 < _path.Count; i++)
            {
                Vector3 seg = _path[i + 1] - _path[i];
                float t = Mathf.Clamp01(Vector3.Dot(me - _path[i], seg) / Mathf.Max(0.01f, seg.sqrMagnitude));
                float d2 = (_path[i] + seg * t - me).sqrMagnitude;
                if (d2 <= best) { best = d2; next = i + 1; }
            }
            if (!_finder.Running && Time.unscaledTime >= _nextRoute && (moved || _path.Count < 2 || best > Strayed * Strayed))
            {
                if (moved) _path.Clear();
                _pathEnd = end; _nextRoute = Time.unscaledTime + RetryAfter;
                _finder.Begin(_player.position, _goal.position, GoalReach);
            }
            if (_finder.Step(SearchPerFrame)) { _path.Clear(); _path.AddRange(_finder.Points); Hide(0); return; }   // vẽ từ khung hình sau
            if (_path.Count < 2) { Hide(0); return; }

            _route.Clear(); _route.Add(me);
            for (int i = next; i < _path.Count; i++) _route.Add(_path[i]);
            DrawRoute(0.2f);
        }

        bool _arrived;   // đã tới đích đang dẫn, chưa rời khỏi đó

        void MarkArrived()
        {
            if (_arrived) return;
            _arrived = true;
            _world.Set(FirstTimeGuide.Flag(_goalTarget));
        }

        /// <summary>Đang dùng đích (nói chuyện, sửa máy, mở cổng…) từ hơi xa cũng tính là đã tới.</summary>
        void NoteUse()
        {
            if (_arrived || _goal == null || _player == null || _state.Current == GameState.Paused || _state.Current == GameState.Loading) return;
            if ((Flat(_goal.position) - Flat(_player.position)).magnitude < Nearby) MarkArrived();
        }

        void DrawMarker()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float bob = Mathf.Sin(Time.time * 3f) * 0.12f;
            _marker.transform.SetPositionAndRotation(_goal.position + Vector3.up * (1.75f + bob), Quaternion.LookRotation(cam.transform.forward, -cam.transform.up));   // hình mũi tên hướng lên, lật xuống
            _marker.enabled = true;
        }

        /// <summary>Tìm vật là đích của nhiệm vụ trong khu đang đứng; khác khu thì là cổng dịch chuyển.</summary>
        bool Resolve()
        {
            var s = GameContext.Services;
            if (s == null) return false;
            if (_areas == null) s.TryGet(out _areas);
            if (_know == null) s.TryGet(out _know);
            if (_inv == null) s.TryGet(out _inv);
            if (_areas == null || _know == null || _areas.IsTransitioning) return false;
            if (_player == null)
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc == null) return false;
                _player = pc.BodyTransform;
            }
            if (Time.unscaledTime < _nextResolve && _goal != null) return true;
            if (Time.unscaledTime < _nextResolve) return false;
            _nextResolve = Time.unscaledTime + 0.5f;

            string here = _areas.Current.Value;
            // Còn đứng ở đích vừa tới mà chưa làm gì: chưa dẫn sang đích khác.
            if (_arrived && _goal != null && _goalKey == _goalTarget + here && !FirstTimeGuide.Finished(_world, _goalTarget)) return true;
            string key = FirstTimeGuide.Next(_world, DailyGoals.Open(_world, _know, _inv), here);
            if (key + here == _goalKey && _goal != null && !key.StartsWith("pickup:")) return true;
            if (key + here != _goalKey) { _path.Clear(); _goal = null; _nextRoute = 0f; _arrived = false; }
            _goalKey = key + here; _goalTarget = key;
            if (key.Length == 0) return false;
            _goal = Locate(key);
            return _goal != null;
        }

        Transform Locate(string key)
        {
            int cut = key.IndexOf(':');
            string kind = cut < 0 ? key : key.Substring(0, cut), id = cut < 0 ? "" : key.Substring(cut + 1);
            switch (kind)
            {
                case "portal": return First<PortalInteractable>(_ => true);
                case "check":
                case "bay": return First<RepairBay>(b => b.ModuleId == id);
                case "npc": return First<NpcPlacement>(n => n.NpcId == id);
                case "book": return First<BookInteractable>(b => b.BookCode == id);
                case "shed": return First<DoorInteractable>(_ => true);
                case "bench": return First<CraftBenchInteractable>(_ => true);
                case "lever": return First<LaunchLeverInteractable>(_ => true);
                case "sampletable": return First<FelixQuestInteractable>(f => f.IsSampleTable);
                case "switchbox": return First<FelixQuestInteractable>(f => !f.IsSampleTable);
                case "pickup":
                    // Đang tới mẫu nào thì giữ mẫu đó, để mũi tên không nhảy qua lại.
                    if (_goal != null && _goal.TryGetComponent(out PickupPoint now) && now.PointId.StartsWith(id) && now.WorthVisiting) return _goal;
                    var near = First<PickupPoint>(p => p.PointId.StartsWith(id) && p.WorthVisiting);
                    if (near != null || !id.StartsWith("A01_AUX01")) return near;
                    var field = GameObject.Find("Waypoint_NgoaiO");   // ban ngày quả chưa nở: dẫn tới bãi trước
                    return field != null ? field.transform : null;
            }
            return null;
        }

        Transform First<T>(System.Predicate<T> match) where T : Component
        {
            Transform found = null; float best = float.MaxValue;
            foreach (var c in FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                float d = (c.transform.position - _player.position).sqrMagnitude;
                if (d < best && match(c)) { best = d; found = c.transform; }
            }
            return found;
        }

        void Hide(int from)
        {
            for (int i = from; i < Count; i++) if (_arrows[i].enabled) _arrows[i].enabled = false;
        }

        static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);

        float _nextSearch;
        bool Find()
        {
            if (_target != null && _player != null) return true;
            if (Time.unscaledTime < _nextSearch) return false;
            _nextSearch = Time.unscaledTime + 1f;
            var pc = FindFirstObjectByType<PlayerController>();
            _player = pc != null ? pc.BodyTransform : null;
            foreach (var d in FindObjectsByType<DocumentInteractable>(FindObjectsSortMode.None))
                if (d.IsDiary) 
                {
                    _target = d.transform; _points.Clear();
                    foreach (Transform child in _target) if (child.gameObject.activeSelf && child.name.StartsWith("GuidePoint")) _points.Add(child);
                    _points.Add(_target);
                    break;
                }
            return _target != null && _player != null;
        }

        static float Ground(Vector3 p)
        {
            // Từ ngang gối trở xuống: lấy mặt đất, bậc thang hay sàn máy, không lấy mặt bàn hay lan can.
            return Physics.Raycast(new Vector3(p.x, 0.45f, p.z), Vector3.down, out var hit, 2f, LayerMask.GetMask(GameLayers.WorldGeometry, "Default"), QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
        }
    }
}
