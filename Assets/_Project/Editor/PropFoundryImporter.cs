using System.IO;
using SevenDays.Core;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Nhập các model đã xuất từ propfoundry.app (FBX + bảng màu PNG) thành prefab <c>PF_*</c>: cấu hình importer, mỗi model một
    /// material URP, gốc ở giữa đáy. Đá có BoxCollider; vách đá, bụi và hoa cỏ thì không. Chạy lại được nhiều lần, prefab được dựng lại.
    /// Menu: SevenDays/Art/Import Prop Foundry (menu dựng map cũng tự gọi).
    /// </summary>
    internal static class PropFoundryImporter
    {
        const string Source = "Assets/Art/ThirdParty/PropFoundry", MaterialFolder = "Assets/_Project/Art/Materials/PropFoundry";
        const string PrefabFolder = "Assets/_Project/Prefabs/ThirdParty/PropFoundry";

        static readonly string[] Names =
        {
            "Rock", "Boulder", "RockCluster", "Cliff", "Bush", "Grass", "Daisy", "Tulip", "Mushroom",
        };

        // Đi xuyên qua được, hoặc (Cliff) đã có tường chắn riêng của map.
        static readonly string[] NoCollider = { "Cliff", "Bush", "Grass", "Daisy", "Tulip", "Mushroom" };

        public static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/PF_{name}.prefab");

        [MenuItem("SevenDays/Art/Import Prop Foundry")]
        public static void Import()
        {
            if (!AssetDatabase.IsValidFolder(Source)) return;   // chưa chép gói model: map giữ khối trống
            GreyboxKit.EnsureFolder(MaterialFolder);
            GreyboxKit.EnsureFolder(PrefabFolder);
            int made = 0;
            foreach (var name in Names)
            {
                string modelPath = $"{Source}/{name}.fbx", palettePath = $"{Source}/{name}_palette.png";
                if (!File.Exists(modelPath)) { Debug.LogWarning("[PropFoundry] Thiếu " + modelPath); continue; }
                ConfigureModel(modelPath);
                ConfigurePalette(palettePath);
                BuildPrefab(name, AssetDatabase.LoadAssetAtPath<GameObject>(modelPath), EnsureMaterial(name, palettePath));
                made++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[PropFoundry] Đã dựng {made}/{Names.Length} prefab trong {PrefabFolder}.");
        }

        static void ConfigureModel(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer.materialImportMode == ModelImporterMaterialImportMode.None && !importer.importAnimation) return;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.SaveAndReimport();
        }

        // Bảng màu là các ô vuông nhỏ: lấy mẫu Point, không nén, không mipmap để màu không lem.
        static void ConfigurePalette(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.filterMode == FilterMode.Point && !importer.mipmapEnabled) return;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        static Material EnsureMaterial(string name, string palettePath)
        {
            string path = $"{MaterialFolder}/MAT_PF_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(palettePath));
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.1f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Bounds VisualBounds(GameObject visual)
        {
            var renderers = visual.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        static void BuildPrefab(string name, GameObject model, Material material)
        {
            var root = new GameObject("PF_" + name);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            foreach (var r in visual.GetComponentsInChildren<Renderer>())
            {
                var materials = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                r.sharedMaterials = materials;
            }
            if (System.Array.IndexOf(NoCollider, name) < 0)
            {
                var bounds = VisualBounds(visual);
                var box = root.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            }
            GreyboxKit.SetLayerRecursive(root, GameLayers.WorldGeometry);
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/PF_{name}.prefab");
            Object.DestroyImmediate(root);
        }
    }
}
