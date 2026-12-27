using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SevenDays.Presentation.World
{
    /// <summary>
    /// Áp seed vị trí (S5.6): mỗi nhóm PickupCandidate trong khu vừa nạp chọn đúng 1 ứng viên (<see cref="SeededPlacement"/>);
    /// các marker ứng viên còn lại bị ẩn. Kết quả tra qua <see cref="Chosen"/> (Inventory/Pickup thật ở GĐ6 dùng).
    /// Placeholder: marker là CandMarker_&lt;anchorId&gt;; sau này thay bằng điểm nhặt thật.
    /// </summary>
    public sealed class PlacementResolver : MonoBehaviour
    {
        PlacementSeed _seed;
        PickupGroupCatalog _catalog;
        System.IDisposable _sub;
        readonly Dictionary<string, WorldAnchor> _chosen = new Dictionary<string, WorldAnchor>();

        public WorldAnchor Chosen(string group) => _chosen.TryGetValue(group, out var a) ? a : null;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null || !s.TryGet(out _seed) || !s.TryGet<EventBus>(out var bus)) return;   // không phụ thuộc IAreaService: AreaManager có thể đăng ký sau
            s.TryGet(out _catalog);
            _sub = bus.Subscribe<AreaChanged>(_ => ResolveAll());
            ResolveAll();
        }

        // Biến marker được chọn thành điểm nhặt thật (placeholder: bi vàng). ID điểm = tên nhóm → cờ Picked_<nhóm>.
        readonly ItemVisualFactory _visuals = new ItemVisualFactory();

        void MakePickup(GameObject marker, string group, PickupGroupCatalog.Entry e)
        {
            var pp = marker.GetComponent<PickupPoint>();
            if (pp == null) pp = marker.AddComponent<PickupPoint>();
            var col = marker.GetComponent<SphereCollider>();
            if (col == null) { col = marker.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 1.6f; }
            marker.layer = LayerMask.NameToLayer(GameLayers.Interactable);
            var marker3d = marker.GetComponent<Renderer>();
            if (marker3d != null) marker3d.enabled = false;   // bi vàng placeholder không còn hiển thị
            pp.Configure(group, new ItemId(e.item), Mathf.Max(1, e.amount), e.nightOnly, null);
            pp.ConfigureRules(e.variant, e.requireFlag, e.lockedReason, e.strength, e.wakeSeconds);
            var existing = marker.transform.Find("ItemVisual");
            if (existing == null)
            {
                var v = _visuals.Create(e.item, e.variant);
                v.transform.SetParent(marker.transform, false);
                var ls = marker.transform.lossyScale;
                v.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, ls.x), 1f / Mathf.Max(0.01f, ls.y), 1f / Mathf.Max(0.01f, ls.z));
                v.transform.localPosition = new Vector3(0f, 0.6f / Mathf.Max(0.01f, ls.y), 0f);
                existing = v.transform;
            }
            pp.SetVisual(existing.gameObject);
        }

        void OnDestroy() { _sub?.Dispose(); }

        public void Refresh() => ResolveAll();

        void ResolveAll()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (sc.isLoaded) Resolve(sc);
            }
        }

        void Resolve(Scene scene)
        {
            var groups = new Dictionary<string, List<WorldAnchor>>();
            foreach (var a in AnchorQuery.Find(scene, AnchorKind.PickupCandidate))
            {
                if (string.IsNullOrEmpty(a.Group)) continue;
                if (!groups.TryGetValue(a.Group, out var l)) groups[a.Group] = l = new List<WorldAnchor>();
                l.Add(a);
            }
            foreach (var kv in groups)
            {
                var list = kv.Value;
                list.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));   // thứ tự ổn định độc lập thứ tự nạp
                int idx = SeededPlacement.Choose(_seed.Value, kv.Key, list.Count);
                _chosen[kv.Key] = list[idx];
                bool hasItem = _catalog != null && _catalog.TryGet(kv.Key, out var entry);
                PickupGroupCatalog.Entry e = default;
                if (hasItem) _catalog.TryGet(kv.Key, out e);
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        for (int i = 0; i < list.Count; i++)
                        {
                            if (t.name != "CandMarker_" + list[i].Id) continue;
                            bool chosen = i == idx;
                            t.gameObject.SetActive(chosen);
                            if (chosen && hasItem)
                            {
                                // Giữ nguyên ứng viên đã chọn theo seed; chỉ dịch marker hiển thị nếu collider che vị trí đứng.
                                if (WorldStandingPosition.TryFind(list[i].transform.position, 6f, out var feet))
                                    t.position = feet + Vector3.up * 0.26f;
                                MakePickup(t.gameObject, kv.Key, e);
                            }
                        }
            }
        }
    }
}
