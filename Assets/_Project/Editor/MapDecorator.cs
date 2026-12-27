using System.Collections.Generic;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Đặt model Prop Foundry lên hai map: vách đá quanh rìa, đá và bụi cây ở vài địa điểm, cây cỏ rải nền. Chỉ thêm hình dưới gốc "Decor",
    /// không đụng anchor, vùng tương tác hay collider của khối. Vị trí rải cố định theo seed nên lần nào dựng cũng giống nhau.
    /// </summary>
    internal static class MapDecorator
    {
        const float CliffWidth = 5.6f;

        public static void Decorate(string areaId, float radius, Transform sites, Transform anchors, Transform boundary, Transform environment)
        {
            if (PropFoundryImporter.Load("Cliff") == null) return;   // chưa có gói Prop Foundry: map giữ khối trống
            var root = new GameObject("Decor").transform;
            Cliffs(root, radius, boundary);
            if (areaId == "BASE") Base(root, sites); else Village(root, sites);
            Scatter(root, areaId, radius, sites, anchors, environment);
        }

        // ---------- từng khu ----------

        static void Base(Transform root, Transform sites)
        {
            Place(root, "RockCluster", -19f, 12f, 40f, 0.9f); Place(root, "RockCluster", 19f, 12f, 220f, 0.9f);
            Place(root, "Boulder", -20f, -14f, 10f, 0.8f); Place(root, "Boulder", 20f, -15f, 130f, 0.7f);
        }

        static void Village(Transform root, Transform sites)
        {
            for (int i = 1; i <= 4; i++) Replace(root, sites, "BuiQua_" + i, "Bush", i * 70f, 1.35f);
            for (int i = 1; i <= 5; i++) Replace(root, sites, "DaLon_" + i, "Boulder", i * 55f, i % 2 == 0 ? 1.25f : 0.85f, "MAT_Lilac");
            Place(root, "RockCluster", -8.6f, 29f, 30f, 0.9f); Place(root, "RockCluster", 8.6f, 29f, 200f, 0.9f);
            Place(root, "RockCluster", 11f, -27.5f, 80f, 0.7f);   // rìa bãi phế liệu
        }

        // ---------- rìa map ----------

        static void Cliffs(Transform root, float radius, Transform boundary)
        {
            foreach (var r in boundary.GetComponentsInChildren<Renderer>()) r.enabled = false;   // collider của tường vẫn chặn người chơi
            float ring = radius + 0.6f;
            int count = Mathf.CeilToInt(2f * Mathf.PI * ring / CliffWidth);
            for (int i = 0; i < count; i++)   // mặt trước vách đá hướng vào trong
            {
                float angle = i * 360f / count;
                var p = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * ring;
                Place(root, "Cliff", p.x, p.z, angle + 180f, 1f + (i % 3) * 0.08f);
            }
        }

        // ---------- rải nền ----------

        static void Scatter(Transform root, string areaId, float radius, Transform sites, Transform anchors, Transform environment)
        {
            var s = new Scatterer(root, areaId == "BASE" ? 41 : 73, radius, sites, anchors, environment);
            float density = radius * radius / (38f * 38f);
            s.Spread("Boulder", 8 * density, 0.6f, 0.9f, 1.8f);
            s.Spread("Rock", 20 * density, 0.4f, 0.9f, 1.3f);
            s.Spread("Bush", 26 * density, 0.8f, 1.3f, 1.3f);
            // Cỏ mọc theo cụm do GrassClumpBuilder dựng (không rải đều nữa).
            s.Spread("Daisy", 50 * density, 0.9f, 1.3f, 0.4f);
            s.Spread("Tulip", 40 * density, 0.9f, 1.3f, 0.4f);
            s.Spread("Mushroom", 24 * density, 1.2f, 2f, 0.4f);
        }

        /// <summary>Rải ngẫu nhiên có seed, tránh khối, đồ đã đặt, lối đi, anchor và khu vực quanh cổng.</summary>
        sealed class Scatterer
        {
            const string Field = "NgoaiO";   // bãi cỏ cao hơn nền 0,2 m: hoa cỏ mọc ngay trên đó

            readonly Transform _root, _field;
            readonly float _radius;
            readonly System.Random _rng;
            readonly List<Bounds> _blocked = new List<Bounds>();
            readonly List<Vector3> _anchors = new List<Vector3>();

            public Scatterer(Transform root, int seed, float radius, Transform sites, Transform anchors, Transform environment)
            {
                _root = root; _radius = radius; _rng = new System.Random(seed); _field = sites.Find(Field);
                foreach (var r in sites.GetComponentsInChildren<Renderer>(true)) if (r.name != "Label" && r.name != Field) _blocked.Add(r.bounds);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!IsCliff(r.transform)) _blocked.Add(r.bounds);
                foreach (var r in environment.GetComponentsInChildren<Renderer>()) if (r.name == "Path") _blocked.Add(r.bounds);
                foreach (var a in anchors.GetComponentsInChildren<WorldAnchor>()) _anchors.Add(a.transform.position);
            }

            // Khung bao của vách đá xoay chéo lấn sâu vào map nên không dùng để chặn.
            static bool IsCliff(Transform t) => t.name.Contains("Cliff") || (t.parent != null && t.parent.name.Contains("Cliff"));

            public void Spread(string name, float count, float minScale, float maxScale, float clear)
            {
                int placed = 0;
                for (int tries = 0; placed < count && tries < count * 25; tries++)
                {
                    float angle = Next() * 360f, distance = Mathf.Sqrt(Next()) * (_radius - 2.5f);
                    var p = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
                    if (!IsFree(p, clear)) continue;
                    Place(_root, name, p.x, p.z, Next() * 360f, Mathf.Lerp(minScale, maxScale, Next()), OnField(p) ? 0.2f : 0f);
                    placed++;
                }
            }

            float Next() => (float)_rng.NextDouble();

            bool IsFree(Vector3 p, float clear)
            {
                foreach (var b in _blocked)
                    if (p.x > b.min.x - clear && p.x < b.max.x + clear && p.z > b.min.z - clear && p.z < b.max.z + clear) return false;
                foreach (var a in _anchors)
                    if (new Vector2(a.x - p.x, a.z - p.z).magnitude < clear + 0.8f) return false;
                return new Vector2(p.x, p.z + _radius - 5f).magnitude > 5f;
            }

            bool OnField(Vector3 p) => _field != null
                && Mathf.Abs(p.x - _field.position.x) < _field.localScale.x / 2f && Mathf.Abs(p.z - _field.position.z) < _field.localScale.z / 2f;
        }

        // ---------- đặt model ----------

        static GameObject Place(Transform root, string name, float x, float z, float yaw, float scale, float y = 0f)
        {
            var prefab = PropFoundryImporter.Load(name);
            if (prefab == null) return null;
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            g.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
            g.transform.localScale = Vector3.one * scale;
            g.isStatic = true;
            return g;
        }

        /// <summary>Thay hình một khối bằng model; collider và vùng tương tác của khối giữ nguyên nên bỏ collider của model.</summary>
        static void Replace(Transform root, Transform sites, string block, string name, float yaw, float scale, string material = null)
        {
            var target = sites.Find(block);
            if (target == null || sites.Find("Model_" + block) != null) return;   // đã có model riêng trong Prefabs/Map
            var g = Place(root, name, target.position.x, target.position.z, yaw, scale);
            if (g == null) return;
            foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var r in target.GetComponentsInChildren<Renderer>()) r.enabled = false;
            if (material != null) foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial = GreyboxMaterials.Get(material);
        }
    }
}
