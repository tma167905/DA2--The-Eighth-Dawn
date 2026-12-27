using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>ART-S5: tài nguyên ánh sáng/ skybox dùng chung (tạo một lần, tái dùng).</summary>
    internal static class ArtLighting
    {
        public static Material EnsureSky()
        {
            const string path = "Assets/_Project/Art/Materials/MAT_Sky_Dawn.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var sh = Shader.Find("TED/DawnSky");
            if (sh == null) { Debug.LogError("[ArtLighting] Không tìm thấy shader TED/DawnSky."); return null; }
            m = new Material(sh) { name = "MAT_Sky_Dawn" };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}

