// The Eighth Dawn - tách texture và material cho nhiều FBX cùng lúc.
// Đặt file này trong thư mục Assets/Editor/ (tạo thư mục nếu chưa có).
// Cách dùng: chọn các FBX trong Project > menu Tools > Eighth Dawn > Extract Materials.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ExtractModelMaterials
{
    const string TexRoot = "Assets/Art/Textures";
    const string MatRoot = "Assets/Art/Materials";
    const float Smoothness = 0.15f;

    [MenuItem("Tools/Eighth Dawn/Extract Materials (selected FBX)")]
    static void Run()
    {
        var paths = Selection.objects
            .Select(AssetDatabase.GetAssetPath)
            .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
            .Distinct().ToArray();
        if (paths.Length == 0)
        {
            EditorUtility.DisplayDialog("Extract Materials", "Hãy chọn các file FBX trong cửa sổ Project trước.", "OK");
            return;
        }
        Directory.CreateDirectory(TexRoot);
        Directory.CreateDirectory(MatRoot);
        int mats = 0;
        try
        {
            // 1. Tách texture trước, để material tách ra sau trỏ tới texture rời.
            for (int i = 0; i < paths.Length; i++)
            {
                var p = paths[i];
                var name = Path.GetFileNameWithoutExtension(p);
                EditorUtility.DisplayProgressBar("Tách texture", name, (float)i / paths.Length);
                var dir = TexRoot + "/" + name;
                Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp != null) imp.ExtractTextures(dir);
            }
            AssetDatabase.Refresh();

            // 2. Tách material, đặt tên MAT_<model>_<tên cũ>, chỉnh Metallic 0 và Smoothness thấp.
            for (int i = 0; i < paths.Length; i++)
            {
                var p = paths[i];
                var name = Path.GetFileNameWithoutExtension(p).Replace("SM_", "");
                EditorUtility.DisplayProgressBar("Tách material", name, (float)i / paths.Length);
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Material>().ToArray())
                {
                    var dest = AssetDatabase.GenerateUniqueAssetPath($"{MatRoot}/MAT_{name}_{m.name}.mat");
                    var err = AssetDatabase.ExtractAsset(m, dest);
                    if (!string.IsNullOrEmpty(err)) { Debug.LogWarning($"{p}: {err}"); continue; }
                    mats++;
                }
                AssetDatabase.WriteImportSettingsIfDirty(p);
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            }
            AssetDatabase.Refresh();

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MatRoot }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null) continue;
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Smoothness);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", Smoothness);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }
        finally { EditorUtility.ClearProgressBar(); }
        Debug.Log($"Xong: {paths.Length} FBX, {mats} material. Texture ở {TexRoot}, material ở {MatRoot}.");
    }
}
