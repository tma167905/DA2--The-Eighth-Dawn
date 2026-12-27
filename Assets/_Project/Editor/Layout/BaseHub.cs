using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SevenDays.EditorTools.Layout
{
    /// <summary>
    /// Sắp xếp lại căn cứ quanh một sân trung tâm (bàn nhật ký): cổng ở nam, cỗ máy ở bắc, bàn gia công ở tây, kho ở đông,
    /// Nolan đứng giữa kho và cỗ máy. Mọi công trình quay mặt về sân để người chơi đứng ở sân là thấy hết.
    /// Chỉ đổi vị trí/hướng; ID, component và liên kết Inspector giữ nguyên. Chạy lại cho cùng kết quả (toạ độ tuyệt đối).
    /// Kèm dọn dẹp chung cho mọi khu: bỏ bệ nghỉ, thêm va chạm cho trụ cổng.
    /// </summary>
    public static class BaseHub
    {
        // Căn cứ thu nhỏ (bán kính vách 14 m, trước là 25 m; vùng đi được R ≈ 13,5 m). Toạ độ theo ảnh top-down: trục dọc ảnh = world +Z.
        public const float Radius = 14f, OldRadius = 25f;
        public static readonly Vector2 Machine = new Vector2(0f, 4.2f);       // ≈ (0, +0,30R)
        public static readonly Vector2 Plaza = new Vector2(0.2f, -1.2f);      // ≈ (0, −0,08R)
        public static readonly Vector2 Craft = new Vector2(-6.2f, 0.3f);      // ≈ (−0,46R, +0,02R), 9–10 giờ
        public static readonly Vector2 Store = new Vector2(6.5f, 0.8f);       // ≈ (+0,48R, +0,06R), 2–3 giờ
        public static readonly Vector2 Nolan = new Vector2(3.5f, 1.3f);       // cạnh cầu thang máy, phía kho
        public static readonly Vector2 Desk = new Vector2(-0.5f, 3.02f);       // bàn nhật ký ở giữa sàn cỗ máy, trước quả cầu năng lượng; chừa lối bên phải
        public const float DeckY = 0.22f, DeskScale = 0.5f;
        public const float GateZ = -9.7f;                                     // ≈ (0, −0,72R)
        public const float SpawnInside = 2.0f;                                // spawn cách mặt phẳng cổng về phía trong

        // Mặt thao tác/cửa quay chéo về phía sân, lệch nhẹ về lối người chơi đi lên từ cổng.
        static readonly Vector2 CraftFaces = new Vector2(0f, -3.0f), StoreFaces = new Vector2(0.4f, -2.8f);
        public static Vector2 CraftFront => Craft + (CraftFaces - Craft).normalized * 1.15f;   // chỗ đứng trước bàn
        public static Vector2 StoreDoor => Store + (StoreFaces - Store).normalized * 1.5f;     // ngay trước cửa kho

        /// <summary>
        /// Thu căn cứ về bán kính <see cref="Radius"/>: co nền cỏ và sương, dời vách ranh giới vào trong, dời cỗ máy (kèm khoang,
        /// anchor, cần gạt) về <see cref="Machine"/>. Bỏ vòng cổng trang trí sau máy: căn cứ chỉ có một cổng. Toạ độ tuyệt đối,
        /// chạy lại không co thêm.
        /// </summary>
        public static void Shrink(Scene scene)
        {
            var art = Root(scene, "Dawn Landscape"); var sites = Root(scene, "Sites"); var anchors = Root(scene, "Anchors");
            var story = Root(scene, "Story"); var boundary = Root(scene, "Boundary"); var decor = Root(scene, "Decor");
            if (art == null || sites == null) return;
            float k = Radius / OldRadius;
            foreach (Transform t in art)
                if (t.name == "Circular meadow" || t.name == "Rolling mist") t.localScale = new Vector3(k, 1f, k);

            if (boundary != null)
            {
                int n = boundary.childCount;
                float rr = Radius + 1.5f - 0.5f, width = 2f * Mathf.PI * rr / Mathf.Max(1, n) + 1.2f;
                for (int i = 0; i < n; i++)
                {
                    var c = boundary.GetChild(i);
                    float ang = i * 360f / n;
                    c.SetPositionAndRotation(Quaternion.Euler(0f, ang, 0f) * Vector3.forward * rr + Vector3.up * c.position.y, Quaternion.Euler(0f, ang, 0f));
                    c.localScale = new Vector3(width, c.localScale.y, c.localScale.z);
                }
            }
            if (decor != null)
            {
                var doomed = new List<GameObject>();
                foreach (Transform t in decor)
                {
                    var flat = new Vector2(t.position.x, t.position.z);
                    if (t.name.StartsWith("PF_Cliff"))
                    {
                        var d = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector2.up;
                        t.position = new Vector3(d.x * (Radius + 0.6f), t.position.y, d.y * (Radius + 0.6f));
                    }
                    else if (flat.magnitude > Radius - 0.8f && !Locked(t)) doomed.Add(t.gameObject);
                }
                foreach (var g in doomed) Object.DestroyImmediate(g);
            }

            // cỗ máy và mọi thứ gắn với nó dời cùng một khoảng; mô-đun giữ nguyên vị trí tương đối
            var machine = sites.Find("Machine");
            if (machine != null && !Locked(machine))
            {
                var shift = new Vector3(Machine.x - machine.position.x, 0f, Machine.y - machine.position.z);
                if (shift.sqrMagnitude > 0.0001f)
                {
                    machine.position += shift;
                    if (anchors != null) foreach (Transform t in anchors) if (t.name.StartsWith("CameraAnchor_M") || t.name.StartsWith("SnapPoint_M")) t.position += shift;
                    var lever = story != null ? story.Find("LaunchLever") : null;
                    if (lever != null) lever.position += shift;
                }
            }

            // Một cổng duy nhất: vòng cổng phía sau máy chỉ là model trang trí (không có PortalInteractable) → bỏ.
            var extra = new List<GameObject>();
            foreach (Transform t in art) if (t.name.StartsWith("SM_BASE_02_Portal") && t.position.z > 0f && !Locked(t)) extra.Add(t.gameObject);
            var ringSite = sites.Find("TeleportRing"); if (ringSite != null && !Locked(ringSite)) extra.Add(ringSite.gameObject);
            foreach (var g in extra) Object.DestroyImmediate(g);

            // camera xem trước khi mở riêng scene: khung lại theo bán kính mới (giữ đèn con của nó)
            var rig = Root(scene, "Standalone Map Camera");
            if (rig != null && rig.TryGetComponent(out Camera previewCam))
            {
                previewCam.orthographicSize = Radius * 1.08f;
                previewCam.farClipPlane = Radius * 5f;
                rig.position = Vector3.up * 2f - rig.forward * (Radius * 2.5f);
            }
        }

        public static void Arrange(Scene scene)
        {
            var art = Root(scene, "Dawn Landscape"); var sites = Root(scene, "Sites"); var anchors = Root(scene, "Anchors"); var story = Root(scene, "Story");
            if (art == null || sites == null) return;
            // Bàn gia công: model + hộp va chạm + vùng tương tác + điểm dẫn đường dời cùng nhau; mặt thao tác chéo về sân.
            MoveGroup(new[] { art.Find("SM_BASE_06_Crafting"), sites.Find("BanGiaCong"), sites.Find("Interact_Craft"), anchors?.Find("Waypoint_BanGiaCong") },
                art.Find("SM_BASE_06_Crafting"), Craft, FaceYaw(Craft, CraftFaces));
            MoveGroup(new[] { art.Find("SM_A01_06_Warehouse"), sites.Find("Kho"), anchors?.Find("Waypoint_Kho") },
                art.Find("SM_A01_06_Warehouse"), Store, FaceYaw(Store, StoreFaces));
            SetXZ(anchors?.Find("Waypoint_BanGiaCong"), CraftFront);
            SetXZ(anchors?.Find("Waypoint_Kho"), StoreDoor);
            var nolan = story != null ? story.Find("Nolan") : null;
            if (nolan != null && !Locked(nolan))
            {
                nolan.position = new Vector3(Nolan.x, nolan.position.y, Nolan.y);
                var model = nolan.Find("NPC04_Nolan");
                if (model != null) model.rotation = Quaternion.Euler(0f, FaceYaw(Nolan, Plaza), 0f);
            }
            JournalDesk(art, story);
            var lever = story != null ? story.Find("LaunchLever") : null;
            if (lever != null && !Locked(lever))
            {
                lever.position = MachineBuilder.LeverPosition;
                // đế cần gạt chắn người (vùng tương tác hình cầu vẫn là trigger ở gốc)
                var leverBase = lever.Find("Base");
                if (leverBase != null && !leverBase.TryGetComponent(out BoxCollider _))
                    leverBase.gameObject.AddComponent<BoxCollider>();
            }
            OrientGate(art, sites, anchors);
        }

        static void SetXZ(Transform t, Vector2 p) { if (t != null && !Locked(t)) t.position = new Vector3(p.x, t.position.y, p.y); }

        /// <summary>
        /// Khối hộp nâu giữa sân là bàn greybox đỡ nhật ký: thay phần hiển thị bằng model bàn có sẵn (SM_INT_01_Reception),
        /// giữ DiaryDesk làm hộp va chạm và Diary (vùng đọc) đặt trên mặt bàn.
        /// </summary>
        static void JournalDesk(Transform art, Transform story)
        {
            var desk = story != null ? story.Find("DiaryDesk") : null; var diary = story != null ? story.Find("Diary") : null;
            if (desk == null || Locked(desk)) return;
            const string name = "SM_INT_01_Reception (bàn nhật ký)";
            var model = art.Find(name);
            if (model == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/SM_INT_01_Reception.fbx");
                if (prefab == null) return;
                model = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, art.gameObject.scene)).transform;
                model.name = name; model.SetParent(art, true);
                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/DawnLandscape/SM_INT_01_Reception.mat");
                if (mat != null) foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            }
            model.localScale = Vector3.one * DeskScale;
            model.SetPositionAndRotation(new Vector3(Desk.x, 0f, Desk.y), Quaternion.Euler(270f, FaceYaw(Desk, new Vector2(0.5f, 1.2f)), 0f));   // quay ra bậc thang
            var b = WorldBounds(model);
            model.position += Vector3.up * (DeckY - b.min.y);
            b = WorldBounds(model);
            // Bàn chắn lối trên sàn sang hai khoang phía sau: vùng bấm của chúng dời ra sát lan can để đứng ngoài với tới.
            foreach (var (id, at) in new[] { ("Interact_M06", new Vector3(-2.35f, 1.2f, 4.75f)), ("Interact_M04", new Vector3(2.35f, 1.2f, 4.6f)) })
            {
                var trigger = GameObject.Find(id);
                if (trigger != null && !Locked(trigger.transform)) trigger.transform.position = at;
            }
            if (desk.TryGetComponent(out MeshRenderer box)) box.enabled = false;   // placeholder không hiển thị nữa, giữ va chạm
            desk.SetPositionAndRotation(new Vector3(b.center.x, b.min.y + b.size.y * 0.33f, b.center.z), Quaternion.identity);
            desk.localScale = new Vector3(b.size.x * 0.85f, b.size.y * 0.66f, b.size.z * 0.85f);
            if (diary != null)
            {
                diary.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z);
                // Model bàn đã có cuốn sổ mở trên mặt quầy; tấm "Paper" greybox nằm lơ lửng giữa lòng bàn nên ẩn đi (vùng đọc giữ nguyên).
                var paper = diary.Find("Paper");
                if (paper != null && paper.TryGetComponent(out MeshRenderer pr)) pr.enabled = false;
            }
        }

        /// <summary>
        /// Cổng duy nhất ở 6 giờ, mặt trước nhìn về cỗ máy. Mặt trước thật của mesh là trục local −Y (phía có sao vàng,
        /// hoa và bậc thềm dài hơn — đã chụp riêng model hai phía); child "PortalFront" đánh dấu hướng này, root được xoay quanh Y cho tới khi
        /// PortalFront trùng hướng cổng → cỗ máy. Vùng tương tác, va chạm trụ và điểm xuất hiện đi theo.
        /// </summary>
        public static float OrientGate(Transform art, Transform sites, Transform anchors)
        {
            Transform gate = null;
            foreach (Transform t in art) if (t.name.StartsWith("SM_BASE_02_Portal") && !Locked(t)) gate = t;
            if (gate == null) return 0f;
            gate.position = new Vector3(0f, gate.position.y, GateZ);
            var machine = new Vector3(Machine.x, 0f, Machine.y);
            float dot = FaceGate(gate, machine, "BASE", out var faced);

            var yaw = Quaternion.LookRotation(faced, Vector3.up);
            var interact = sites.Find("Portal_Interact");
            if (interact != null)
            {
                interact.SetPositionAndRotation(gate.position + faced * 0.45f + Vector3.up * 1f, yaw);
                if (interact.TryGetComponent(out BoxCollider box)) { box.center = Vector3.zero; box.size = new Vector3(4.4f, 2f, 3.0f); }
            }
            var placeholder = sites.Find("Gate_Portal_Placeholder");
            if (placeholder != null) placeholder.position = new Vector3(gate.position.x, placeholder.position.y, gate.position.z);
            var spawn = anchors != null ? anchors.Find("Spawn_Default") : null;
            if (spawn != null)
            {
                var at = gate.position + faced * SpawnInside;
                spawn.SetPositionAndRotation(new Vector3(at.x, 0.1f, at.z), Quaternion.LookRotation(Vector3.ProjectOnPlane(machine - at, Vector3.up).normalized, Vector3.up));
            }
            return dot;
        }

        /// <summary>
        /// Xoay root của model cổng quanh Y cho tới khi mặt trước thật (child "PortalFront") nhìn về `target`.
        /// Mặt trước thật của mesh SM_BASE_02_Portal là local −Y (phía có bốn sao vàng, hoa và cụm bậc thềm dài hơn; đã chụp riêng
        /// model hai phía), local +Z = hướng lên (FBX xoay 270° quanh X). Trả về Dot(mặt trước, hướng mong muốn).
        /// </summary>
        public static float FaceGate(Transform gate, Vector3 target, string area, out Vector3 faced)
        {
            var front = gate.Find("PortalFront");
            if (front == null)
            {
                front = new GameObject("PortalFront").transform;
                front.SetParent(gate, false);
            }
            front.localPosition = new Vector3(0f, -1.2f, 0f);
            front.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var desired = Vector3.ProjectOnPlane(target - gate.position, Vector3.up).normalized;
            var current = Vector3.ProjectOnPlane(front.forward, Vector3.up).normalized;
            gate.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(current, desired, Vector3.up), Vector3.up) * gate.rotation;
            faced = Vector3.ProjectOnPlane(front.forward, Vector3.up).normalized;
            float dot = Vector3.Dot(faced, desired);
            if (dot < 0.98f) Debug.LogError($"[Gate] {area}: cổng chưa quay vào trong (dot {dot:F3}).");
            if (Vector3.Angle(front.up, Vector3.up) > 2f) Debug.LogError($"[Gate] {area}: cổng không dựng đứng.");
            return dot;
        }

        /// <summary>
        /// Cổng A01 (khu định cư): giữ nguyên vị trí, chỉ xoay để mặt trước nhìn vào trung tâm làng. Vùng tương tác xoay theo;
        /// điểm xuất hiện giữ chỗ cũ (phía trong cổng) và quay lưng lại cổng.
        /// </summary>
        public static float OrientVillageGate(Scene scene)
        {
            var art = Root(scene, "Dawn Landscape");
            if (art == null) return 0f;
            Transform gate = null;
            foreach (Transform t in art) if (t.name.StartsWith("SM_BASE_02_Portal") && !Locked(t)) gate = t;
            if (gate == null) return 0f;
            var center = new Vector3(0f, gate.position.y, 0f);
            float dot = FaceGate(gate, center, "A01", out var faced);
            var sites = Root(scene, "Sites");
            var interact = sites != null ? sites.Find("Portal_Interact") : null;
            if (interact != null) interact.rotation = Quaternion.LookRotation(faced, Vector3.up);
            var anchors = Root(scene, "Anchors");
            var spawn = anchors != null ? anchors.Find("Spawn_Default") : null;
            if (spawn != null && !Locked(spawn))
            {
                var away = Vector3.ProjectOnPlane(spawn.position - gate.position, Vector3.up);
                if (Vector3.Dot(away, faced) > 0.5f) spawn.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                else Debug.LogError("[Gate] A01: điểm xuất hiện không nằm phía trước cổng.");
            }
            Debug.Log($"[Gate] A01: cổng quay vào làng, dot {dot:F3}, yaw {gate.eulerAngles.y:F0}.");
            return dot;
        }

        /// <summary>Yaw để mặt trước (forward) hướng từ `from` về `to`.</summary>
        static float FaceYaw(Vector2 from, Vector2 to) { var d = to - from; return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }

        /// <summary>Quay cả nhóm quanh tâm của `pivot` cho tới khi pivot có yaw mong muốn, rồi dời tâm tới `target`.</summary>
        static void MoveGroup(Transform[] members, Transform pivot, Vector2 target, float yaw)
        {
            if (pivot == null || Locked(pivot)) return;
            var center = pivot.position;
            var turn = Quaternion.Euler(0f, Mathf.DeltaAngle(pivot.eulerAngles.y, yaw), 0f);
            var shift = new Vector3(target.x, center.y, target.y) - center;
            foreach (var t in members)
            {
                if (t == null) continue;
                var local = t.position - center;
                t.SetPositionAndRotation(center + shift + turn * local, turn * t.rotation);
            }
        }

        // ---------------- dọn dẹp chung ----------------

        /// <summary>Bỏ bệ nghỉ (khối vuông + chữ "Nghỉ") theo góp ý người chơi. Cơ chế nghỉ trong mã vẫn còn nếu cần đặt lại.</summary>
        public static int RemoveRestSpots(Scene scene)
        {
            var sites = Root(scene, "Sites");
            if (sites == null) return 0;
            var doomed = new List<GameObject>();
            foreach (Transform t in sites) if (t.name.StartsWith("Rest_") && !Locked(t)) doomed.Add(t.gameObject);
            foreach (var g in doomed) Object.DestroyImmediate(g);
            return doomed.Count;
        }

        /// <summary>
        /// Trụ cổng (và vòng dịch chuyển) không có va chạm nên nhân vật đi xuyên qua đá. Thêm hai khối ở hai trụ, chừa lòng vòng ở giữa
        /// để người chơi bước vào (bước vào giữa vòng = dùng cổng).
        /// </summary>
        public static void PortalColliders(Scene scene)
        {
            var art = Root(scene, "Dawn Landscape");
            if (art == null) return;
            foreach (Transform t in art)
            {
                if (!t.name.StartsWith("SM_BASE_02_Portal") || Locked(t)) continue;
                var old = t.Find("Va chạm trụ");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var holder = new GameObject("Va chạm trụ").transform;
                holder.SetParent(t, false);
                holder.SetPositionAndRotation(new Vector3(t.position.x, t.position.y, t.position.z), Quaternion.Euler(0f, t.eulerAngles.y, 0f));
                holder.localScale = new Vector3(1f / t.lossyScale.x, 1f / t.lossyScale.y, 1f / t.lossyScale.z);
                // kích thước theo khung ngang của cổng (bỏ qua xoay 270 của FBX)
                var b = WorldBounds(t);
                var right = Quaternion.Euler(0f, t.eulerAngles.y, 0f) * Vector3.right;
                float halfWidth = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(right.x), 0f, Mathf.Abs(right.z))));
                var fwd = Quaternion.Euler(0f, t.eulerAngles.y, 0f) * Vector3.forward;
                float halfDepth = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(fwd.x), 0f, Mathf.Abs(fwd.z))));
                float pillar = Mathf.Max(0.7f, halfWidth * 0.26f);
                foreach (float side in new[] { -1f, 1f })
                {
                    var go = new GameObject(side < 0 ? "Trụ trái" : "Trụ phải");
                    go.transform.SetParent(holder, false);
                    go.transform.localPosition = new Vector3(side * (halfWidth - pillar * 0.5f), b.size.y * 0.5f, 0f);
                    go.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
                    go.AddComponent<BoxCollider>().size = new Vector3(pillar, b.size.y, halfDepth * 1.3f);
                }
            }
        }

        public static Bounds WorldBounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static bool Locked(Transform t) => t != null && t.GetComponentInParent<LayoutLock>(true) != null;
        static Transform Root(Scene s, string n) { foreach (var r in s.GetRootGameObjects()) if (r.name == n) return r.transform; return null; }
    }
}
