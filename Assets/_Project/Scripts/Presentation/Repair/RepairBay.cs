using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.CameraSystem;
using SevenDays.Presentation.Interaction;
using UnityEngine;
using SevenDays.Presentation.Player;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Repair
{
    /// <summary>Phần tử kéo/bấm trong workspace (placeholder primitive, va chạm trigger trên layer Anchor).</summary>
    public sealed class RepairPart : MonoBehaviour { public int index; public string kind = ""; public Renderer tint; }

    /// <summary>
    /// Khoang mô-đun M01–M06 (S6.6, GDD §6, §9.4). E → camera góc nhìn thứ nhất cố định tại CameraAnchor, state Repair (đồng hồ vẫn chạy 1×);
    /// danh sách việc của mô-đun (phím số), M = manual (0×), Enter = xác nhận/chạy thử, Esc = thoát.
    /// Mọi khoang vẽ bằng bảng phẳng <see cref="ModuleBoard"/>: M01, M02, M05 theo hình chương 4 GDD; M03, M04, M06 (đã sửa sẵn) dùng <see cref="FlatPart"/>.
    /// Logic (trạng thái, phụ thuộc, giao dịch vật tư, T) ở Core.MachineState; lớp này chỉ là giao diện và nhập liệu.
    /// </summary>
    public sealed class RepairBay : MonoBehaviour, IInteractable
    {
        [SerializeField] string moduleId = "M01";
        [SerializeField] Transform cameraAnchor;
        [SerializeField] Transform workAnchor;     // SnapPoint của khoang: gốc mặt phẳng thao tác
        [SerializeField] Material matPart, matLatch, matTarget, matDone;
        [SerializeField] RepairVisualSet visuals;   // hình từ RepairKit; null → primitive

        // dịch vụ
        IGameInput _input; GameStateStack _state; MachineState _machine; Inventory _inv; KnowledgeState _know;
        WorldState _world; RepairUiState _ui; PlacementSeed _seed; TutorialSettings _tut; TimeManager _time;
        CameraDirector _director;
        WatchTracker _watch; CoolingTimer _cooling; StoryCatalog _story; ToastState _toast;

        bool _active, _manual;
        float _exitAt;
        readonly List<RepairTaskEntry> _tasks = new List<RepairTaskEntry>();
        int _sel;
        GameObject _root;
        IBayPuzzle _puzzle;

        readonly List<Renderer> _hidden = new List<Renderer>();   // hình nhân vật ẩn khi đang ở khoang

        [SerializeField] Transform machineRoot;    // cỗ máy liền khối: bộ phận nào chắn giữa camera và chỗ sửa thì ẩn tạm

        public string Prompt => Repaired ? MachineParts.Name(moduleId) : (_world != null && InspectRules.NeedsLook(_world, moduleId) ? "E — Kiểm tra " : "E — Sửa ") + MachineParts.Lower(moduleId);

        /// <summary>
        /// Mọi việc của bộ phận đã xong thì khóa khoang. Hai ngoại lệ: chế độ thử sửa chữa, và lúc đồng hồ còn cắm trong khe
        /// (phải vào rút được, nếu không cốt truyện bị kẹt).
        /// </summary>
        public bool Repaired
        {
            get
            {
                if (_machine == null || (_world != null && _world.IsSet(StoryFlags.Practice))) return false;
                if (moduleId == "M02" && Story.LocatorSlot.Enabled(this) && _watch.Location == WatchLocation.InSlot) return false;
                bool any = false;
                foreach (var t in _machine.Tasks)
                {
                    if (t.module != moduleId) continue;
                    if (!_machine.IsCompleted(t.id)) return false;
                    any = true;
                }
                return any;
            }
        }
        public string ModuleId => moduleId;
        public Vector3 FocusPoint => transform.position;
        public Transform WorkAnchor => workAnchor;
        public Material MatPart => matPart; public Material MatLatch => matLatch; public Material MatTarget => matTarget; public Material MatDone => matDone;
        public RepairVisualSet Visuals => visuals;
        public MachineState Machine => _machine; public Inventory Inv => _inv; public KnowledgeState Know => _know; public WorldState World => _world;
        public EventBus Bus => _bus; EventBus _bus;
        public IGameInput Input => _input; public int Seed => _seed != null ? _seed.Value : 0;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _input); s.TryGet(out _state); s.TryGet(out _machine); s.TryGet(out _inv); s.TryGet(out _know);
            s.TryGet(out _world); s.TryGet(out _bus); s.TryGet(out _ui); s.TryGet(out _seed); s.TryGet(out _tut); s.TryGet(out _time);
            s.TryGet(out _watch); s.TryGet(out _cooling); s.TryGet(out _story); s.TryGet(out _toast);
            _director = FindFirstObjectByType<CameraDirector>();
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (_machine == null || _ui == null || cameraAnchor == null || _director == null) { reason = "Khoang chưa sẵn sàng."; return false; }
            if (!_active && Repaired) { reason = "Đã sửa xong"; return false; }
            return !_active;
        }

        public void Interact()
        {
            if (_active || !CanInteract(out _)) return;
            _tasks.Clear();
            foreach (var t in _machine.Tasks) if (t.module == moduleId) _tasks.Add(t);
            _active = true; _manual = false; _exitAt = 0f;
            _state.SetBase(GameState.Repair);
            _director.EnterAnchored(View);
            SetPlayerVisible(false);   // nhân vật đứng giữa camera và bàn sửa sẽ che linh kiện
            HideOccluders();
            _world.Set(InspectRules.Seen(moduleId));
            _world.Set(new FlagId("Tut_AtBay"));        // bước 1 tutorial: đã đến khoang (cờ vô hại khi không có tutorial)
            _ui.Visible = true; _ui.Feedback = string.Empty;
            _sel = 0;
            _ui.DoneAt = -100f;
            SelectTask(FirstImplemented());
        }

        bool CanStart(string id) => HasPuzzle(id) && !_machine.IsCompleted(id) && _machine.MissingPrerequisites(id).Count == 0;
        List<MachineState.Shortage> Missing(string id) => _machine.MissingToStart(id, _inv, _know);

        /// <summary>Việc mở sẵn khi vào khoang: ưu tiên việc đã đủ vật liệu.</summary>
        int FirstImplemented()
        {
            for (int i = 0; i < _tasks.Count; i++) if (CanStart(_tasks[i].id) && Missing(_tasks[i].id).Count == 0) return i;
            for (int i = 0; i < _tasks.Count; i++) if (CanStart(_tasks[i].id)) return i;
            return 0;
        }

        static bool HasPuzzle(string id) => CreatePuzzle(id) != null;

        static IBayPuzzle CreatePuzzle(string id)
        {
            switch (id)
            {
                case "R01": return new R01Puzzle();
                case "R02": return new R02Puzzle();
                case "R03": return new R03Puzzle();
                case "R04": return new R04Puzzle();
                case "R05": return new R05Puzzle();
                case "R06": return new R06Puzzle();
                case "R07": return new R07Puzzle();
                case "R08": return new R08Puzzle();
                case "R09": return new R09Puzzle();
                case "R10": return new R10Puzzle();
                case "R11": return new R11Puzzle();
                case "R12": return new R12Puzzle();
                case "R13": return new R13Puzzle();
                case "R14": return new R14Puzzle();
                case "R15": return new R15Puzzle();
                case "R16": return new R16Puzzle();
                case "R17": return new R17Puzzle();
                case "R18": return new R18Puzzle();
                case "R19": return new R19Puzzle();
                case "R20": return new R20Puzzle();
                case "R21": return new R21Puzzle();
                case "R22": return new R22Puzzle();
                case "R23": return new R23Puzzle();
                case "R24": return new R24Puzzle();
                default: return null;
            }
        }

        /// <summary>Chọn việc theo mã khi workspace đang mở (dùng cho kiểm thử).</summary>
        public bool SelectTaskById(string id)
        {
            if (!_active) return false;
            for (int i = 0; i < _tasks.Count; i++) if (_tasks[i].id == id) { SelectTask(i); return true; }
            return false;
        }

        void SelectTask(int i)
        {
            if (i < 0 || i >= _tasks.Count) return;
            _sel = i;
            ClearPuzzle();
            ResetHints();
            _ui.Feedback = string.Empty;
            var t = _tasks[i];
            BuildWorkspaceRoot(t.id);
            if (!HasPuzzle(t.id)) { ShowPreview(t.id); Say("Việc này chưa làm được trong bản này. Xem sổ tay bằng phím M."); return; }
            // Còn khóa hoặc thiếu vật liệu thì không dựng linh kiện để kéo; dòng dưới bảng và cột trái nói lý do.
            if (Missing(t.id).Count > 0 || (!_machine.Begin(t.id) && !_machine.IsCompleted(t.id))) { ShowPreview(t.id); return; }
            _puzzle = CreatePuzzle(t.id);
            _puzzle.Build(this, _flatBoard && ModuleBoard.Bench(moduleId) ? Bench(_root.transform) : _root.transform);
        }

        /// <summary>Dựng tạm cảnh workspace để xem/chụp trong Editor; người gọi tự huỷ đối tượng trả về.</summary>
        public GameObject BuildPreview(string taskId, bool showPart)
        {
            BuildWorkspaceRoot(taskId);
            if (showPart) ShowPreview(taskId);
            var r = _root; _root = null;
            return r;
        }

        /// <summary>Gốc mặt phẳng thao tác + tấm nền mô-đun + đèn làm việc.</summary>
        void BuildWorkspaceRoot(string taskId)
        {
            _root = new GameObject("RepairWorkspace_" + taskId);
            var offset = visuals != null ? visuals.boardOffset : Vector3.zero;
            _root.transform.SetPositionAndRotation(workAnchor.position + offset, Quaternion.identity);
            if (ModuleBoard.Supports(moduleId))
            {
                // Bảng phẳng theo hình M01/M02/M05 (GDD chương 4), canh vừa khung hình camera của khoang.
                FitBoard(_root.transform, workAnchor.position.z + offset.z);
                // Việc còn khóa thì không có puzzle nào vẽ linh kiện của nó, nên bảng tự vẽ đủ trạng thái.
                bool locked = _machine != null && !_machine.IsCompleted(taskId) && (_machine.MissingPrerequisites(taskId).Count > 0 || (_inv != null && _know != null && Missing(taskId).Count > 0));
                ModuleBoard.Draw(this, _root.transform, moduleId, locked ? string.Empty : taskId, taskId);
                _flatBoard = true;
                return;
            }
            var background = HybridArt.Card(_root.transform, moduleId, 7.35f);
            if (background)
            {
                _board = background;
                background.transform.localPosition = new Vector3(0, -.32f, .44f);
                background.color = new Color(.42f,.45f,.48f,1f);
                background.sortingOrder = -20;
                return;
            }
            var plate = visuals != null ? visuals.Backplate(moduleId) : null;
            if (plate == null) return;
            var board = Instantiate(plate, _root.transform);
            board.transform.localPosition = new Vector3(0f, 0f, 0.1f);
            board.transform.localScale = Vector3.one * visuals.boardScale;
            var lamp = new GameObject("WorkLight").AddComponent<Light>();
            lamp.transform.SetParent(_root.transform, false); lamp.transform.localPosition = new Vector3(-0.6f, 0.8f, -1.4f);
            lamp.type = LightType.Point; lamp.range = 4f; lamp.intensity = 1.2f; lamp.color = new Color(1f, 0.92f, 0.8f); lamp.shadows = LightShadows.None;
        }

        /// <summary>Mặt bàn phóng to cho các việc đặt tọa độ theo mét (M03, M04, M06).</summary>
        static Transform Bench(Transform board)
        {
            var bench = new GameObject("Bench").transform;
            bench.SetParent(board, false);
            bench.localPosition = FlatPart.Origin;
            bench.localScale = new Vector3(FlatPart.Scale, FlatPart.Scale, 1f);
            return bench;
        }

        /// <summary>Màu phẳng ứng với vật liệu trạng thái của khoang.</summary>
        Color Tone(Material m) => m == matPart ? PanelArt.Burnt : m == matLatch ? PanelArt.Accent : m == matDone ? PanelArt.Ok : PanelArt.Recess;

        Transform _flatView;
        /// <summary>Chỗ đặt camera: bảng phẳng thì nhìn vuông góc (bảng không bị méo hình thang), khoang khác giữ anchor cũ.</summary>
        Transform View
        {
            get
            {
                if (!ModuleBoard.Supports(moduleId)) return cameraAnchor;
                if (_flatView == null)
                {
                    _flatView = new GameObject("FlatView").transform;
                    _flatView.SetParent(transform, false);
                    _flatView.SetPositionAndRotation(cameraAnchor.position, Quaternion.identity);
                }
                return _flatView;
            }
        }

        /// <summary>Tranh cỗ máy (Art/UI/07_Repair) phủ kín phía sau bảng, làm tối để bảng nổi lên.</summary>
        void Backdrop(Transform board, Vector3 eye, float visH, float visW, float dist)
        {
            var art = HybridArt.Card(board, ModuleBoard.BackdropOf(moduleId), 1f);
            if (art == null) return;
            const float back = 1.25f;   // đặt lùi sau bảng một phần tư khoảng cách
            float ratio = art.sprite.rect.width / art.sprite.rect.height;
            float w = Mathf.Max(visW, visH * ratio) * back * 1.04f;
            art.transform.position = eye + Vector3.forward * (dist * back);
            art.transform.localScale = Vector3.one * (w / board.localScale.x);
            art.color = new Color(0.50f, 0.50f, 0.54f, 1f);
            art.sortingOrder = -20;
            // Tấm tối rất rộng sau tranh: lúc camera còn đang lướt vào không lộ cảnh ngoài.
            var dark = PanelArt.Rect(board, "BackdropFill", Vector3.zero, 9000f, 6000f, new Color(0.09f, 0.13f, 0.14f), 0f, 0f);
            dark.transform.position = eye + Vector3.forward * (dist * (back + 0.05f));
        }

        /// <summary>
        /// Đặt gốc bảng vào chỗ camera khoang nhìn thẳng tới và co giãn cho cả bảng (kể cả viền) nằm trong khung hình,
        /// chừa phía trên cho lời thoại và phía dưới cho dòng phím.
        /// </summary>
        void FitBoard(Transform board, float planeZ)
        {
            var cam = Cam;
            float fov = _director != null ? _director.AnchoredFov : 55f;
            float aspect = cam != null ? cam.aspect : 16f / 9f;
            Vector3 eye = View.position, fwd = View.forward;
            float t = Mathf.Abs(fwd.z) > 0.05f ? (planeZ - eye.z) / fwd.z : 2f;
            var hit = eye + fwd * Mathf.Max(0.3f, t);
            float dist = Vector3.Distance(eye, hit);
            float visH = 2f * dist * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), visW = visH * aspect;
            float boardW = (PanelArt.BoardW + 36f) * PanelArt.Px, boardH = (PanelArt.BoardH + 36f) * PanelArt.Px;
            // Vùng dành cho bảng tính theo màn ảo cao 720 của HUD.
            float px = cam != null ? cam.pixelHeight : 1080f, ui = Mathf.Max(0.75f, px / RepairUiState.RefHeight);
            float sh = px / ui, sw = sh * aspect, unit = visH / sh;
            float left = RepairUiState.BoardLeft, right = sw - RepairUiState.BoardRightMargin, top = RepairUiState.BoardTop, bottom = Mathf.Min(RepairUiState.BoardBottom, sh - 86f);
            float k = Mathf.Min((right - left) * unit / boardW, (bottom - top) * unit / boardH);
            board.SetPositionAndRotation(new Vector3(hit.x + ((left + right) * 0.5f - sw * 0.5f) * unit, hit.y - ((top + bottom) * 0.5f - sh * 0.5f) * unit, planeZ), Quaternion.identity);
            board.localScale = Vector3.one * k;
            Backdrop(board, eye, visH, visW, dist);
        }

        /// <summary>Việc chưa thao tác/đang khóa: trưng linh kiện R## lên nền.</summary>
        void ShowPreview(string taskId)
        {
            if (_flatBoard) return;   // bảng phẳng đã vẽ trạng thái mọi linh kiện
            var prefab = visuals != null ? visuals.Part(taskId) : null;
            if (prefab == null || _root == null) return;
            var part = Instantiate(prefab, _root.transform);
            part.transform.localPosition = new Vector3(0f, -0.1f, -0.05f);
            part.transform.localScale = Vector3.one * visuals.previewScale;
        }

        SpriteRenderer _board;
        bool _flatBoard;
        Camera _workCamera;
        int _originalMask;
        CameraClearFlags _originalClear;
        Color _originalColor;
        readonly List<Renderer> _workspaceGraphics = new List<Renderer>();

        // Only draw the work surface. Keep the existing raycast layers on interactive handles.
        void LateUpdate()
        {
            if (!_active || (!_board && !_flatBoard) || !_root) { RestoreCamera(); return; }
            var cam = Cam;
            if (!cam) return;
            if (_workCamera != cam)
            {
                RestoreCamera();
                _workCamera = cam;
                _originalMask = cam.cullingMask;
                _originalClear = cam.clearFlags;
                _originalColor = cam.backgroundColor;
                cam.cullingMask = LayerMask.GetMask(GameLayers.Anchor, "UI");
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = _flatBoard ? new Color(.16f, .14f, .12f) : new Color(.06f,.15f,.16f);
            }
            _root.GetComponentsInChildren(true, _workspaceGraphics);
            int anchor = LayerMask.NameToLayer(GameLayers.Anchor);
            foreach (var graphic in _workspaceGraphics)
                if (graphic.gameObject.layer != anchor && graphic.gameObject.layer != 5)
                    graphic.gameObject.layer = 5;
        }

        void RestoreCamera()
        {
            if (_workCamera)
            {
                _workCamera.cullingMask = _originalMask;
                _workCamera.clearFlags = _originalClear;
                _workCamera.backgroundColor = _originalColor;
            }
            _workCamera = null;
        }

        void ClearPuzzle()
        {
            StopHold(); _grabbed = false;
            _board = null; _flatBoard = false;
            _workspaceGraphics.Clear();
            RestoreCamera();
            _puzzle = null;
            if (_root != null) Destroy(_root);
            _root = null;
        }

        public void Say(string msg)
        {
            _ui.FeedbackBad = false;
            _ui.Feedback = msg; _ui.FeedbackUntil = Time.unscaledTime + 4f;
        }

        /// <summary>Phản hồi thử chưa đạt: như <see cref="Say"/> và báo cho lớp âm thanh.</summary>
        public void Fail(string msg) { Say(msg); _ui.FeedbackBad = true; Sound(RepairSoundAction.Error); _hintFailed = true; }

        // ---------- gợi ý ba bậc (GDD v3.4 §5.3) ----------
        bool _hintFailed;
        float _hintClock;

        void ResetHints() { _hintFailed = false; _hintClock = 0f; if (_ui != null) _ui.HintLadder = string.Empty; }

        void TickHints()
        {
            if (_sel >= _tasks.Count || _machine.IsCompleted(_tasks[_sel].id)) { _ui.HintLadder = string.Empty; return; }
            if (_hintFailed) _hintClock += Time.unscaledDeltaTime;   // lúc mở sổ tay không đếm
            _ui.HintLadder = RepairHints.Text(_tasks[_sel], RepairHints.Level(_hintFailed, _hintClock));
        }

        /// <summary>Thời gian thao tác tốn thêm trên đồng hồ game (mài lõi chuẩn 30 giây, kỹ 90 giây — GDD v3.4 §5.6).</summary>
        public void SpendGameTime(float seconds) { if (_time != null && seconds > 0f) _time.Tick(seconds, true); }

        // ---------- cốt truyện đồng hồ (GDD v3.4 §9) ----------
        public WatchTracker Watch => _watch;
        public string StoryLine(string id) => _story != null ? _story.Line(id) : string.Empty;

        /// <summary>Câu thoại ở đầu màn hình, còn hiện sau khi rời khoang.</summary>
        public void Toast(string lineId, float seconds)
        {
            if (_toast == null) return;
            _toast.Text = StoryLine(lineId); _toast.Until = Time.unscaledTime + seconds;
        }

        public float CoolingLeft => _cooling != null && _time != null ? _cooling.Remaining(_time.ActiveSeconds) : 0f;
        public void StartCooling() { if (_cooling != null && _time != null) _cooling.Start(_time.ActiveSeconds); }

        /// <summary>Đóng khoang ở khung hình kế rồi mở đối chất (không đóng ngay vì puzzle đang chạy dở).</summary>
        public void LeaveForConfrontation()
        {
            if (!GameContext.Services.TryGet(out Story.StoryDirector director)) return;
            director.QueueConfrontation();
            _exitAt = Time.unscaledTime;
        }

        // ---------- phản hồi âm thanh (không ảnh hưởng gameplay) ----------
        bool _inInput, _grabbed, _holding;
        Vector2 _lastPointer;

        void Sound(RepairSoundAction action, string partKind = "")
        {
            if (_active && _sel < _tasks.Count) _bus?.Publish(new RepairFeedback(_tasks[_sel].id, partKind, action));
        }

        void SoundFromInput()
        {
            if (_input == null) return;
            if (_input.PrimaryPressed)
            {
                var part = Pick();
                if (part != null) { _grabbed = true; Sound(RepairSoundAction.Grab, part.kind); }
                _lastPointer = _input.Pointer;
            }
            bool moving = _input.PrimaryHeld && ((Vector2)_input.Pointer - _lastPointer).sqrMagnitude > 1f;
            if (_input.PrimaryHeld) _lastPointer = _input.Pointer;
            if (moving && !_holding) { _holding = true; Sound(RepairSoundAction.HoldStart); }
            if (_input.PrimaryReleased || !_input.PrimaryHeld)
            {
                StopHold();
                if (_grabbed && _input.PrimaryReleased) Sound(RepairSoundAction.Release);
                _grabbed = false;
            }
        }

        void StopHold()
        {
            if (!_holding) return;
            _holding = false; Sound(RepairSoundAction.HoldStop);
        }

        // ---------- tiện ích dùng chung cho puzzle ----------
        public GameObject MakePart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, string kind, int index, float colliderRadius = 0f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localScale = scale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.layer = LayerMask.NameToLayer(GameLayers.Anchor);
            var sc = go.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = colliderRadius > 0 ? colliderRadius : 0.5f;
            var p = go.AddComponent<RepairPart>(); p.kind = kind; p.index = index;
            return go;
        }

        /// <summary>Phần tử có hình từ prefab: gốc scale 1 mang collider (bán kính mét) + RepairPart, hình là con. Không có prefab → null.</summary>
        public GameObject MakeSkinned(GameObject prefab, string name, Transform parent, Vector3 localPos, float scale, string kind, int index, float radius)
        {
            string icon = kind == "gear" ? "CRA02" : kind == "plate" ? "CRA01" :
                          kind == "crystal" ? "CRA05" : kind == "core" ? "MAT04" : null;
            if (icon != null && HybridArt.Get(icon))
            {
                var token = new GameObject(name);
                token.transform.SetParent(parent,false);
                token.transform.localPosition = localPos;
                token.layer = LayerMask.NameToLayer(GameLayers.Anchor);
                var trigger = token.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = radius;
                var part = token.AddComponent<RepairPart>();
                part.kind = kind;
                part.index = index;
                part.tint = HybridArt.Card(token.transform, icon, radius * 2.55f);
                return token;
            }
            if (prefab == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            go.layer = LayerMask.NameToLayer(GameLayers.Anchor);
            var sc = go.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = radius;
            var vis = Instantiate(prefab, go.transform);
            vis.transform.localPosition = Vector3.zero; vis.transform.localScale = Vector3.one * scale;
            var p = go.AddComponent<RepairPart>(); p.kind = kind; p.index = index;
            var tint = vis.transform.Find("Tint"); if (tint != null) p.tint = tint.GetComponent<Renderer>();
            return go;
        }

        /// <summary>Phần tử bấm/kéo: hình từ prefab, không có thì primitive cùng bán kính.</summary>
        public GameObject Token(GameObject prefab, string name, Transform parent, Vector3 pos, float scale, string kind, int index, float radius, Material fallback)
        {
            var go = MakeSkinned(prefab, name, parent, pos, scale, kind, index, radius);
            return go != null ? go : MakePart(PrimitiveType.Sphere, name, parent, pos, Vector3.one * (radius * 2f), fallback, kind, index, 0.5f);
        }

        /// <summary>Khối trang trí không va chạm. keepLocalScale: dùng <paramref name="size"/> thay cho scale.</summary>
        public GameObject Deco(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 size = default, bool useSize = false)
        {
            if (_flatBoard) return FlatPart.Box(parent, name, pos, scale.x, scale.y, Tone(mat));
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = useSize ? size : scale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        public TextMesh Label(Transform parent, string text, Vector3 localPos, float size)
        {
            // z nông thôi: chữ nổi xa mặt bảng sẽ lệch khỏi linh kiện khi ở gần mép khung hình
            if (_flatBoard) return FlatPart.Text(parent, text, new Vector3(localPos.x, localPos.y, Mathf.Max(localPos.z, text.Length == 1 ? -0.05f : -0.02f)), size, PanelArt.Ink);
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.text = text; tm.fontSize = 64; tm.characterSize = size; tm.anchor = TextAnchor.MiddleCenter;
            return tm;
        }

        public void SetMat(GameObject go, Material m)
        {
            if (m == null || go == null) return;
            var part = go.GetComponent<RepairPart>();
            var r = part != null && part.tint != null ? part.tint : go.GetComponentInChildren<MeshRenderer>();
            if (r is SpriteRenderer art) art.color = m == matDone ? new Color(.58f,1f,.69f) : Color.white;
            else if (r != null) r.sharedMaterial = m;
            if (_inInput && m == matDone) Sound(RepairSoundAction.Step);   // bỏ qua khi dựng lại trạng thái đã lưu
        }

        static Camera Cam => Camera.main;

        public RepairPart Pick()
        {
            if (_input == null || Cam == null) return null;
            var ray = Cam.ScreenPointToRay(_input.Pointer);
            int mask = 1 << LayerMask.NameToLayer(GameLayers.Anchor);
            return Physics.Raycast(ray, out var hit, 50f, mask, QueryTriggerInteraction.Collide) ? hit.collider.GetComponent<RepairPart>() : null;
        }

        /// <summary>Điểm con trỏ trên mặt phẳng thao tác (z = gốc workspace), tọa độ thế giới.</summary>
        public bool PointerOnPlane(out Vector3 world)
        {
            world = default;
            if (_input == null || Cam == null || _root == null) return false;
            var ray = Cam.ScreenPointToRay(_input.Pointer);
            var plane = new Plane(Vector3.back, _root.transform.position);
            if (!plane.Raycast(ray, out float d)) return false;
            world = ray.GetPoint(d);
            return true;
        }

        /// <summary>Điểm con trỏ trên mặt phẳng thao tác, theo tọa độ cục bộ của bảng.</summary>
        public bool PointerLocal(out Vector3 local)
        {
            local = default;
            if (!PointerOnPlane(out var world)) return false;
            local = _root.transform.InverseTransformPoint(world);
            return true;
        }

        /// <summary>Tiếng "cạch" khi một bước thao tác đạt (bỏ qua lúc dựng lại trạng thái đã lưu).</summary>
        public void Step() { if (_inInput) Sound(RepairSoundAction.Step); }

        public void OnTaskCompleted(string id)
        {
            ResetHints();
            if (_machine.TryGetTask(id, out var done)) { _ui.DoneTitle = done.title; _ui.DoneGain = done.weightUnits / 100f; _ui.DoneAt = Time.unscaledTime; }
            // Tutorial: xong R05 thì rời workspace để màn "Ngày đầu tiên" hiện.
            if (id == "R05" && _tut != null && _tut.Enabled && _time != null && _time.Day == 1 && _time.Phase == DayPhase.DayOpening) _exitAt = Time.unscaledTime + 1.5f;
            // Lắp xong lõi mà Nolan đang giữ đồng hồ: rời khoang để Nolan nhờ sang khu định cư (StoryDirector.QueueInvite).
            if (id == "R07" && _watch != null && _watch.Location == WatchLocation.NolanHas) _exitAt = Time.unscaledTime + 1.5f;
        }

        void Update()
        {
            if (!_active) return;
            var kb = Keyboard.current;

            if (_exitAt > 0f && Time.unscaledTime >= _exitAt) { Exit(); return; }
            if (_state.Current != GameState.Repair && _state.Current != GameState.Reading) return;   // lớp phủ khác đang chiếm

            RefreshUi();
            if (kb == null) return;

            if (_manual)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame) CloseManual();
                return;
            }
            if (kb.escapeKey.wasPressedThisFrame) { Exit(); return; }
            if (kb.mKey.wasPressedThisFrame) { OpenManual(); return; }

            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
            for (int i = 0; i < _tasks.Count && i < keys.Length; i++)
                if (kb[keys[i]].wasPressedThisFrame && i != _sel) { SelectTask(i); return; }

            TickHints();
            if (_puzzle != null)
            {
                _inInput = true;
                SoundFromInput();
                // Nút THỬ trên bảng làm việc như Enter.
                if (_input != null && _input.PrimaryPressed && Pick() is RepairPart test && test.kind == "test") _puzzle.Confirm(this);
                else _puzzle.Tick(this);
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) _puzzle.Confirm(this);
                _inInput = false;
            }
        }

        void OpenManual()
        {
            if (_tasks.Count == 0) return;
            StopHold(); _grabbed = false;
            _manual = true; _ui.ManualVisible = true;
            var t = _tasks[_sel];
            _ui.ManualSymptoms = RepairSymptoms.For(moduleId);
            _ui.ManualTitle = t.title; _ui.ManualText = t.manual;
            if (_puzzle is IHasManualNote note) _ui.ManualText += "\n\n" + note.ManualNote;
            _state.Push(GameState.Reading);   // manual dừng đồng hồ (GDD §2.3)
        }

        void CloseManual()
        {
            _manual = false; _ui.ManualVisible = false;
            _state.Remove(GameState.Reading);
        }

        void RefreshUi()
        {
            _ui.Title = MachineParts.Name(moduleId).ToUpperInvariant();
            _ui.ProgressLine = $"T = {_machine.ProgressPercent():0.00} %";
            _ui.Selected = _sel;
            _ui.Progress = (float)_machine.ProgressPercent();
            _ui.Rows.Clear(); _ui.Names.Clear(); _ui.Marks.Clear();
            _ui.Detail = string.Empty;
            for (int i = 0; i < _tasks.Count; i++)
            {
                var t = _tasks[i];
                var st = _machine.Status(t.id);
                string tag = st == RepairStatus.Completed ? "✓ xong" : st == RepairStatus.InProgress ? "đang làm" : st == RepairStatus.Damaged ? "hỏng" : st == RepairStatus.ReRepairing ? "sửa lại" : "chưa làm";
                var miss = _machine.MissingPrerequisites(t.id);
                string lockTxt = miss.Count > 0 ? ".  " + string.Join("; ", miss) : "";
                string note = HasPuzzle(t.id) ? "" : "  [chưa có thao tác]";
                string mark = st == RepairStatus.Completed ? "  ✓" : miss.Count > 0 ? "  (khóa)" : "";
                _ui.Rows.Add($"{i + 1}  {t.title}{mark}");
                _ui.Names.Add(t.title);
                _ui.Marks.Add(st == RepairStatus.Completed ? RepairUiState.RowMark.Done : miss.Count > 0 ? RepairUiState.RowMark.Locked : RepairUiState.RowMark.Open);
                if (i == _sel) _ui.Detail = $"{t.title} — {tag}{lockTxt}{note}";
            }
            _ui.SideNote = _puzzle is IHasSideNote side ? side.SideNote : string.Empty;
            _ui.Need = string.Empty;
            _ui.Guide = GuideFor(_tasks[_sel].id);
        }

        /// <summary>Dòng "làm gì tiếp" luôn hiện dưới bảng.</summary>
        string GuideFor(string id)
        {
            if (_machine.IsCompleted(id))
            {
                int next = FirstImplemented();
                if (CanStart(_tasks[next].id)) return Missing(_tasks[next].id).Count == 0
                    ? $"Việc này đã xong. Nhấn phím {next + 1} để làm tiếp: {_tasks[next].title}."
                    : "Việc này đã xong. Nhấn Esc để rời khoang, đi tìm vật liệu cho việc sau.";
                foreach (var t in _tasks) if (!_machine.IsCompleted(t.id)) return "Việc này đã xong. Việc còn lại đang khóa, nhấn Esc để rời khoang.";
                return "Bộ phận này đã sửa xong. Nhấn Esc để rời khoang.";
            }
            if (_machine.MissingPrerequisites(id).Count > 0) return "Việc này còn khóa. Xem lý do ở cột bên trái.";
            if (_puzzle == null)
            {
                _ui.Need = RepairSupplies.Describe(Missing(id));
                if (_ui.Need.Length > 0) return "Chưa đủ đồ để làm việc này. Xem thứ còn thiếu ở cột bên trái.";
            }
            return _puzzle is IGuided guided ? guided.Guide(this) : string.Empty;
        }

        public void Exit()
        {
            if (!_active) return;
            if (_manual) CloseManual();
            _active = false;
            ClearPuzzle();
            _ui.Visible = false; _ui.ManualVisible = false;
            _director.ExitToExploration();
            SetPlayerVisible(true);
            _state.SetBase(GameState.Playing);
            _bus?.Publish(new RepairWorkspaceClosed());   // SaveService lưu ngay khi thoát
        }

        void SetPlayerVisible(bool visible)
        {
            if (visible) { foreach (var r in _hidden) if (r != null) r.enabled = true; _hidden.Clear(); return; }
            var player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
            var body = player.transform.parent != null ? player.transform.parent : player.transform;   // PlayerController ở GameplayRoot, model ở VisualRoot
            foreach (var r in body.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; _hidden.Add(r); }
        }

        /// <summary>
        /// Các bộ phận khác của cỗ máy nằm giữa camera và mặt phẳng sửa thì ẩn tạm (trả lại khi thoát cùng hình nhân vật).
        /// Vùng xét: rộng ±2 m quanh chỗ sửa, từ camera tới ngay trước mặt phẳng sửa, cao hơn mép dưới khung sửa.
        /// </summary>
        void HideOccluders()
        {
            if (machineRoot == null || cameraAnchor == null || workAnchor == null) return;
            Vector3 cam = cameraAnchor.position, work = workAnchor.position;
            foreach (var r in machineRoot.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                var b = r.bounds;
                bool between = b.min.z < work.z - 0.05f && b.max.z > cam.z;
                bool across = b.max.x > work.x - 2f && b.min.x < work.x + 2f;
                bool high = b.max.y > work.y - 1.2f;
                if (between && across && high) { r.enabled = false; _hidden.Add(r); }
            }
        }

        void OnDisable() { RestoreCamera(); if (_active && _state != null && _director != null) Exit(); }
    }

    /// <summary>Việc sửa cho biết bước cần làm ngay lúc này; bảng luôn hiện dòng đó.</summary>
    public interface IGuided { string Guide(RepairBay bay); }

    /// <summary>Việc sửa có ghi chú thêm ở cột trái.</summary>
    public interface IHasSideNote { string SideNote { get; } }

    /// <summary>Một thao tác sửa chữa (view + nhập liệu). Logic hoàn tất đi qua MachineState.</summary>
    public interface IBayPuzzle
    {
        void Build(RepairBay bay, Transform root);
        void Tick(RepairBay bay);
        void Confirm(RepairBay bay);
    }
}
