using SevenDays.Core;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>Tiện ích dựng primitive greybox (dùng cho prefab/scene builder).</summary>
    public static class GreyboxKit
    {
        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale,
            string material, string layer = null, Vector3? euler = null, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.GetComponent<MeshRenderer>().sharedMaterial = GreyboxMaterials.Get(material);
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (layer != null) go.layer = LayerMask.NameToLayer(layer);
            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, string material, string layer = GameLayers.WorldGeometry, Vector3? euler = null)
            => Primitive(PrimitiveType.Cube, name, parent, pos, size, material, layer, euler);

        public static GameObject Child(string name, Transform parent, Vector3? pos = null, Vector3? euler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos ?? Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            return go;
        }

        public static void SetLayerRecursive(GameObject go, string layer)
        {
            int l = LayerMask.NameToLayer(layer);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = l;
        }

        /// <summary>Gán trường serialized (kể cả private [SerializeField]) bằng SerializedObject.</summary>
        public static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) throw new System.ArgumentException($"{target.GetType().Name} không có trường '{field}'.");
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetString(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
