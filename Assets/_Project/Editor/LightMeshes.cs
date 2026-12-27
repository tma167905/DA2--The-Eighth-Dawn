using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Mô hình gốc trong Assets/Art/Models có 1–2 triệu tam giác. Trong cảnh phải hiển thị bản "_Near" do <see cref="HybridBake"/> tạo
    /// (cùng gốc toạ độ, cùng khung bao). Chỉ đổi lưới hiển thị trên bản đặt trong cảnh: prefab connection, vật liệu và va chạm giữ nguyên.
    /// </summary>
    public static class LightMeshes
    {
        const string Source = "Assets/Art/Models/", Light = "Assets/_Project/HybridMeshes/";

        public static int Apply(GameObject root)
        {
            int n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (!path.StartsWith(Source)) continue;
                var near = AssetDatabase.LoadAssetAtPath<Mesh>(Light + Path.GetFileNameWithoutExtension(path) + "_Near.asset");
                if (near == null) continue;
                Undo.RecordObject(mf, "Dùng lưới nhẹ");
                mf.sharedMesh = near;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
                n++;
            }
            return n;
        }

        [MenuItem("SevenDays/Tối ưu/Dùng lưới nhẹ cho các cảnh đang mở")]
        public static void ApplyOpenScenes()
        {
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var scene = EditorSceneManager.GetSceneAt(i);
                int n = 0;
                foreach (var root in scene.GetRootGameObjects()) n += Apply(root);
                if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log($"[LightMeshes] {scene.name}: đổi {n} lưới.");
            }
        }
    }
}
