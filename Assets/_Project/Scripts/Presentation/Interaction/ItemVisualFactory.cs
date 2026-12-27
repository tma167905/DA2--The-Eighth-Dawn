using System.Collections.Generic;
using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Dựng hình dạng vật phẩm nhặt từ primitive theo mã GDD (MAT/COM/CON/AUX/RARE) — thay bi vàng placeholder (ART-S5). Chỉ hiển thị:
    /// không collider, không logic. Thay bằng model thật sau mà không đổi PickupPoint (đổi <see cref="Create"/> hoặc visual được gán).
    /// Material tạo lúc chạy từ màu theo bảng GDD §9.1; một thể hiện giữ cache nên Presentation không phụ thuộc Editor.
    /// </summary>
    public sealed class ItemVisualFactory
    {
        readonly Dictionary<int, Material> _mats = new Dictionary<int, Material>();

        static readonly Color Cream = Hex("F5E6C8"), Gold = Hex("F2C66D"), Sage = Hex("A8B99A"), Mint = Hex("9BCBB8"), Sky = Hex("9DC9DD"),
            Lilac = Hex("B8A6CE"), Wood = Hex("A87956"), Terracotta = Hex("D98B68"), Brass = Hex("C4A16A"), Steel = Hex("63777D"), Dark = Hex("4B3A2A");

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        Material Mat(Color c, float emission = 0f)
        {
            int key = c.GetHashCode() * 31 + (int)(emission * 100f);
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Lit"); if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh) { name = "MAT_Item_" + ColorUtility.ToHtmlStringRGB(c) };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            if (emission > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * emission); }
            _mats[key] = m;
            return m;
        }

        GameObject Part(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Vector3? euler = null, float emission = 0f)
        {
            var g = GameObject.CreatePrimitive(t);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            if (euler.HasValue) g.transform.localRotation = Quaternion.Euler(euler.Value);
            g.GetComponent<MeshRenderer>().sharedMaterial = Mat(c, emission);
            return g;
        }

        /// <summary>Hình vật phẩm cao ~0,5 m, đặt cao 0,6 m so với marker; tự xoay/nhấp nhô.</summary>
        public GameObject Create(string itemCode, string variant = "")
        {
            var root = new GameObject("ItemVisual");
            var card = SevenDays.Data.HybridArt.Card(root.transform, SevenDays.Data.HybridArt.IdOf(itemCode, variant), 0.92f);
            if (card)
            {
                card.gameObject.AddComponent<PickupFacing>();
                return root;
            }
            // Legacy items without a card still have a visible pickup.
            var v = new GameObject("Shape").transform; v.SetParent(root.transform, false);
            switch (itemCode)
            {
                case "MAT01":
                    Part(v, PrimitiveType.Cube, new Vector3(0, -0.1f, 0), new Vector3(0.5f, 0.22f, 0.34f), Steel);
                    Part(v, PrimitiveType.Cube, new Vector3(0.04f, 0.1f, 0), new Vector3(0.38f, 0.2f, 0.3f), Brass, new Vector3(0, 25, 0));
                    Part(v, PrimitiveType.Cube, new Vector3(-0.15f, 0.26f, 0.02f), new Vector3(0.16f, 0.14f, 0.16f), Steel, new Vector3(20, 10, 30)); break;
                case "MAT02":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.28f, 0.22f, 0.28f), Terracotta, new Vector3(90, 0, 0));
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0, -0.22f), new Vector3(0.36f, 0.02f, 0.36f), Brass, new Vector3(90, 0, 0));
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0, 0.22f), new Vector3(0.36f, 0.02f, 0.36f), Brass, new Vector3(90, 0, 0)); break;
                case "MAT03":
                    Part(v, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.5f, 0.3f, 0.42f), Mint);
                    Part(v, PrimitiveType.Sphere, new Vector3(0.12f, 0.2f, 0.05f), new Vector3(0.26f, 0.2f, 0.24f), Mint); break;
                case "MAT04":
                    Part(v, PrimitiveType.Cube, Vector3.zero, new Vector3(0.34f, 0.34f, 0.34f), Gold, new Vector3(45, 30, 0), 0.5f);
                    Part(v, PrimitiveType.Cube, new Vector3(0.2f, -0.12f, 0), new Vector3(0.16f, 0.16f, 0.16f), Gold, new Vector3(30, 10, 45), 0.5f); break;
                case "MAT05":
                    Part(v, PrimitiveType.Cube, Vector3.zero, new Vector3(0.2f, 0.46f, 0.2f), Lilac, new Vector3(0, 30, 12), 0.5f);
                    Part(v, PrimitiveType.Cube, new Vector3(0.14f, -0.1f, 0.04f), new Vector3(0.12f, 0.28f, 0.12f), Sky, new Vector3(0, 10, -22), 0.5f); break;
                case "COM01":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.14f, 0.22f, 0.14f), Cream, new Vector3(90, 0, 0));
                    Part(v, PrimitiveType.Cylinder, new Vector3(-0.24f, 0, 0), new Vector3(0.18f, 0.03f, 0.18f), Brass, new Vector3(0, 0, 90));
                    Part(v, PrimitiveType.Cylinder, new Vector3(0.24f, 0, 0), new Vector3(0.18f, 0.03f, 0.18f), Brass, new Vector3(0, 0, 90)); break;
                case "COM02":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.34f, 0.17f, 0.34f), Sky);
                    Part(v, PrimitiveType.Cylinder, new Vector3(0.28f, 0.08f, 0), new Vector3(0.1f, 0.14f, 0.1f), Brass, new Vector3(0, 0, 90));
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.22f, 0), new Vector3(0.16f, 0.06f, 0.16f), Steel); break;
                case "COM03":
                    Part(v, PrimitiveType.Cube, Vector3.zero, new Vector3(0.4f, 0.14f, 0.26f), Cream);
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.15f, 0), new Vector3(0.06f, 0.14f, 0.06f), Terracotta, new Vector3(0, 0, 20));
                    Part(v, PrimitiveType.Sphere, new Vector3(-0.05f, 0.3f, 0), Vector3.one * 0.1f, Gold); break;
                case "COM04":
                    Part(v, PrimitiveType.Cube, Vector3.zero, new Vector3(0.34f, 0.06f, 0.34f), Dark);
                    for (int i = 0; i < 4; i++) { Part(v, PrimitiveType.Cube, new Vector3(-0.21f, 0, -0.12f + i * 0.08f), new Vector3(0.08f, 0.02f, 0.03f), Gold); Part(v, PrimitiveType.Cube, new Vector3(0.21f, 0, -0.12f + i * 0.08f), new Vector3(0.08f, 0.02f, 0.03f), Gold); }
                    Part(v, PrimitiveType.Cube, new Vector3(0, 0.05f, 0), new Vector3(0.14f, 0.04f, 0.14f), Mint, null, 0.4f); break;
                case "COM05":
                    Part(v, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.3f, Sky);
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.3f, 0), new Vector3(0.03f, 0.18f, 0.03f), Steel);
                    Part(v, PrimitiveType.Sphere, new Vector3(0, 0.5f, 0), Vector3.one * 0.07f, Gold, null, 0.6f); break;
                case "CON01":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.3f, 0.18f, 0.3f), Terracotta);
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.2f, 0), new Vector3(0.32f, 0.04f, 0.32f), Brass); break;
                case "CON02":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.28f, 0.16f, 0.28f), Steel);
                    Part(v, PrimitiveType.Cylinder, new Vector3(0.2f, 0.14f, 0), new Vector3(0.05f, 0.14f, 0.05f), Brass, new Vector3(0, 0, -50));
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.03f, 0.1f), Gold); break;
                case "CON03":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.22f, 0.2f, 0.22f), Sky);
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.26f, 0), new Vector3(0.09f, 0.08f, 0.09f), Sky);
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.36f, 0), new Vector3(0.11f, 0.03f, 0.11f), Brass); break;
                case "AUX01":
                    Part(v, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.34f, Gold, null, 1.2f);
                    Part(v, PrimitiveType.Sphere, new Vector3(0, 0.2f, 0), new Vector3(0.18f, 0.08f, 0.18f), Sage, new Vector3(0, 0, 15)); break;
                case "AUX02":
                    for (int i = 0; i < 3; i++) Part(v, PrimitiveType.Cylinder, new Vector3(-0.1f + i * 0.1f, 0, 0), new Vector3(0.05f, 0.3f, 0.05f), Sage, new Vector3(10 * (i - 1), 0, 6 * (1 - i)));
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.22f, 0.03f, 0.22f), Wood, new Vector3(0, 0, 90)); break;
                case "RARE01":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.34f, 0.025f, 0.34f), Gold, new Vector3(90, 0, 0), 0.3f);
                    Part(v, PrimitiveType.Cylinder, new Vector3(0, 0, 0.02f), new Vector3(0.22f, 0.015f, 0.22f), Terracotta, new Vector3(90, 0, 0)); break;
                case "RARE02":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.22f, 0.2f, 0.22f), Steel);
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.3f, 0.03f, 0.3f), Brass); break;
                case "RARE03":
                    Part(v, PrimitiveType.Cube, Vector3.zero, new Vector3(0.18f, 0.5f, 0.18f), Lilac, new Vector3(10, 30, 16), 0.9f); break;
                case "RARE04":
                    Part(v, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.34f, 0.04f, 0.34f), Brass, new Vector3(90, 0, 0));
                    for (int i = 0; i < 8; i++) { float a = i * 45f * Mathf.Deg2Rad; Part(v, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 0.19f, Mathf.Sin(a) * 0.19f, 0), new Vector3(0.07f, 0.07f, 0.05f), Brass, new Vector3(0, 0, i * 45f)); } break;
                default:
                    Part(v, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.35f, Gold, null, 0.5f); break;
            }
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0, -0.55f, 0), new Vector3(0.9f, 0.01f, 0.9f), Cream, null, 0.35f);   // vòng báo hiệu dưới chân
            var spin = v.gameObject.AddComponent<PickupSpin>();
            return root;
        }
    }

    /// <summary>Xoay chậm + nhấp nhô nhẹ cho hình vật phẩm (chỉ hiển thị).</summary>
    public sealed class PickupFacing : MonoBehaviour
    {
        void LateUpdate()
        {
            var camera = Camera.main;
            if (!camera) return;
            transform.rotation = camera.transform.rotation;
            float pulse = Mathf.Sin(Time.time * 2.2f + transform.parent.position.x);
            transform.localPosition = Vector3.up * (pulse * 0.05f);
        }
    }

    public sealed class PickupSpin : MonoBehaviour
    {
        float _y0;
        void Start() { _y0 = transform.localPosition.y; }
        void Update()
        {
            transform.Rotate(0f, 50f * Time.deltaTime, 0f, Space.Self);
            var p = transform.localPosition; p.y = _y0 + Mathf.Sin(Time.time * 2f) * 0.05f; transform.localPosition = p;
        }
    }
}
