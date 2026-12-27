using System.IO;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Material đơn sắc MAT_* theo bảng màu chuẩn GDD §9.1 (Docs/13). Tạo/tái dùng asset trong Assets/_Project/Materials.
    /// Placeholder cho greybox — thay bằng material nghệ thuật sau mà không đổi tên slot.
    /// </summary>
    public static class GreyboxMaterials
    {
        public const string Folder = "Assets/_Project/Materials";

        public static readonly (string name, string hex)[] Palette =
        {
            ("MAT_WarmLight",  "#F5E6C8"),
            ("MAT_WarmGold",   "#F2C66D"),
            ("MAT_GreenGray",  "#A8B99A"),
            ("MAT_Mint",       "#9BCBB8"),
            ("MAT_LightBlue",  "#9DC9DD"),
            ("MAT_Lilac",      "#B8A6CE"),
            ("MAT_Bronze",     "#A87956"),
            ("MAT_Terracotta", "#D98B68"),
            ("MAT_DarkBrown",  "#4B3A2A"),
            ("MAT_BlackBrown", "#2F2A26"),
            ("MAT_Interact",   "#E8743B"),
        };

        public static void EnsureAll()
        {
            foreach (var (name, _) in Palette) Get(name);
        }

        public static Material Get(string name)
        {
            string hex = null;
            foreach (var (n, h) in Palette) if (n == name) hex = h;
            if (hex == null) throw new System.ArgumentException("Material không có trong bảng màu: " + name);

            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = name };
            ColorUtility.TryParseHtmlString(hex, out var color);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0f);
            mat.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
