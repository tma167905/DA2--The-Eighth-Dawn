using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Cấu hình gói hình 2D trong Assets/_Project/Art/UI theo Huong_dan.txt: Sprite, nền trong suốt, không mipmap. Ảnh toàn màn hình
    /// (bảng sửa, cốt truyện, menu) giữ tối đa 2048 px. Menu: SevenDays/Art/Configure UI Art (menu Story tự gọi).
    /// </summary>
    internal static class UiArtImporter
    {
        public const string Folder = "Assets/_Project/Art/UI", FontFolder = "Assets/_Project/Art/Fonts";

        public static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}.png");

        [MenuItem("SevenDays/Art/Configure UI Art")]
        public static void Configure()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null || importer.textureType == TextureImporterType.Sprite) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = importer.DoesSourceTextureHaveAlpha();
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
        }
    }
}
