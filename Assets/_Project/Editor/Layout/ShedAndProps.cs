using System.Linq;
using SevenDays.Core;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Thay hình khối tạm bằng mô hình có sẵn: ẩn tấm cửa kho, giấu đồ trong kho tới khi mở khóa, cần khởi động và bệ sổ khách dùng mô hình thật.
    /// Chạy lại bao nhiêu lần cũng được; chạy lại sau khi dựng lại map.
    /// </summary>
    internal static class ShedAndProps
    {
        const string Scenes = "Assets/_Project/Scenes/", Look = "Hình";

        [MenuItem("SevenDays/Layout/Thay khối tạm (kho, cần gạt, bệ sổ)")]
        public static void Run() => Debug.Log("[ShedAndProps] " + Village() + " · " + Base());

        static Transform Find(Scene s, string name) => s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == name);

        static Scene Open(string name)
        {
            var s = SceneManager.GetSceneByName(name);
            return s.isLoaded ? s : EditorSceneManager.OpenScene(Scenes + name + ".unity", OpenSceneMode.Additive);
        }

        static string Village()
        {
            bool wasOpen = SceneManager.GetSceneByName("Area_A01").isLoaded;
            var s = Open("Area_A01");
            // Nhà kho đã có cửa gỗ trong mô hình: tấm cam chỉ còn là vùng tương tác.
            var door = Find(s, "KhoSauXuong_Door");
            door.GetComponent<MeshRenderer>().enabled = false;

            var shelf = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == "SM_INT_01_Bookshelf").OrderBy(t => (t.position - Find(s, "Shelf_BOOK02").position).sqrMagnitude).First();
            var hidden = new[] { Find(s, "Shelf_BOOK02"), Find(s, "Shelf_BOOK02 body"), shelf, Find(s, "TornPage") }.Where(t => t != null).ToArray();
            var gate = door.GetComponent<FlagVisibility>();
            if (gate == null) gate = door.gameObject.AddComponent<FlagVisibility>();
            var so = new SerializedObject(gate);
            so.FindProperty("flag").FindPropertyRelative("value").stringValue = VillageFlags.ShedOpened.Value;
            var list = so.FindProperty("targets");
            list.arraySize = hidden.Length;
            for (int i = 0; i < hidden.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = hidden[i].gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();

            var stand = Find(s, "GuestBookStand");
            stand.GetComponent<MeshRenderer>().enabled = false;
            // Trang giấy khối của sổ khách lơ lửng trên bệ mới; mô hình bệ đã có sách nên chỉ giữ vùng đọc.
            foreach (var r in Find(s, "GuestBook").GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
            var holder = Holder(stand.parent, "GuestBookStand_" + Look, new Vector3(stand.position.x, 0f, stand.position.z));
            Model(holder, "SM_INT_01_Reception", 180f, 0.72f, true);
            Finish(s, wasOpen);
            return "kho " + hidden.Length + " vật";
        }

        static string Base()
        {
            bool wasOpen = SceneManager.GetSceneByName("Area_BASE").isLoaded;
            var s = Open("Area_BASE");
            var lever = Find(s, "LaunchLever");
            foreach (var n in new[] { "Base", "Handle", "Knob" }) { var r = lever.Find(n)?.GetComponent<MeshRenderer>(); if (r != null) r.enabled = false; }
            var holder = Holder(lever, Look, new Vector3(lever.position.x, 0f, lever.position.z));
            Model(holder, "SM_MACHINE_07_Lever", 180f, 1.35f, false);
            Finish(s, wasOpen);
            return "cần gạt";
        }

        static Transform Holder(Transform parent, string name, Vector3 at)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            return go.transform;
        }

        /// <summary>Đặt lưới có sẵn (trục đứng của lưới là Z), chỉnh chiều cao và cho chân chạm đất. Vật tĩnh trong làng dùng lưới nhẹ.</summary>
        static void Model(Transform holder, string id, float yaw, float height, bool stayStatic)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/HybridMeshes/" + id + (stayStatic ? "_Far.asset" : "_Near.asset"));
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/DawnLandscape/" + id + ".mat");
            if (mesh == null || mat == null) { Debug.LogError("[ShedAndProps] Thiếu " + id); return; }
            var go = new GameObject(id);
            go.transform.SetParent(holder, false);
            go.transform.localRotation = Quaternion.Euler(-90f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = Enumerable.Repeat(mat, mesh.subMeshCount).ToArray();
            go.transform.localScale = Vector3.one * (height / r.bounds.size.y);
            var b = r.bounds;
            go.transform.position += new Vector3(holder.position.x - b.center.x, holder.position.y - b.min.y, holder.position.z - b.center.z);
            go.isStatic = stayStatic;
        }

        static void Finish(Scene s, bool wasOpen)
        {
            EditorSceneManager.MarkSceneDirty(s);
            EditorSceneManager.SaveScene(s);
            if (!wasOpen) EditorSceneManager.CloseScene(s, true);
        }
    }
}
