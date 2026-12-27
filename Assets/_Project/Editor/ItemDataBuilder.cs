using System.IO;
using SevenDays.Data;
using SevenDays.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Dựng ItemDefinition (GDD §4, §4.2) + ItemCatalog và nối vào GameRoot của Persistent (S6.1).
    /// Chạy lại được (idempotent): cập nhật asset có sẵn. Chưa gồm TOOL/BOOK (S6.x sau).
    /// </summary>
    public static class ItemDataBuilder
    {
        const string Folder = "Assets/_Project/Data/Items";

        // (mã, tên, nhóm, việc liên quan, số đơn vị cần cho 12 việc sửa (GDD v3.4 §3.3), mô tả)
        static readonly (string id, string name, ItemCategory cat, string tasks, int min, string desc)[] Items =
        {
            ("MAT01", "Hợp kim thô", ItemCategory.Material, "R01,R03", 3, "Nguyên liệu cần gia công thành tấm/bánh răng."),
            ("MAT02", "Kim loại dẫn điện", ItemCategory.Material, "R09,R10", 0, "Nguyên liệu dẫn điện, cần gia công."),
            ("MAT03", "Polymer đàn hồi", ItemCategory.Material, "R09,R10,R14", 0, "Nguyên liệu đàn hồi dùng làm gioăng, đệm."),
            ("MAT04", "Đá năng lượng thô", ItemCategory.Material, "R06,R07", 1, "Đá năng lượng chưa tinh chế."),
            ("MAT05", "Tinh thể quang học", ItemCategory.Material, "R22", 0, "Tinh thể dùng cho bộ phận quang học."),
            ("COM01", "Cầu chì", ItemCategory.Component, "R12", 0, "Linh kiện: kiểm tra tải trước khi lắp."),
            ("COM02", "Bơm tuần hoàn", ItemCategory.Component, "R15", 0, "Linh kiện: kiểm tra lưu lượng và đầu nối."),
            ("COM03", "Công tắc", ItemCategory.Component, "R17", 2, "Linh kiện đã được Felix kiểm tra."),
            ("COM04", "Chip điều khiển", ItemCategory.Component, "R18", 1, "Linh kiện: kiểm tra giao thức."),
            ("COM05", "Cảm biến cộng hưởng", ItemCategory.Component, "R21", 0, "Linh kiện: kiểm tra băng tần và cổng."),
            ("CON01", "Hợp chất liên kết", ItemCategory.Consumable, "R02,R09", 1, "Vật liệu tiêu hao để kết dính."),
            ("CON02", "Dầu bôi trơn", ItemCategory.Consumable, "R04", 1, "Vật liệu tiêu hao để bôi trơn."),
            ("CON03", "Dung dịch làm mát", ItemCategory.Consumable, "R16", 0, "Vật liệu tiêu hao cho hệ làm mát."),
            ("AUX01", "Quả phát sáng", ItemCategory.Aux, "", 2, "Chỉ hiện ban đêm; đổi dầu bôi trơn."),
            ("AUX02", "Sợi thực vật", ItemCategory.Aux, "", 0, "Đổi lấy polymer."),
            ("CRA01", "Tấm kết cấu", ItemCategory.Crafted, "R01", 0, "Gia công từ hai hợp kim thô."),
            ("CRA02", "Bánh răng", ItemCategory.Crafted, "R03", 0, "Gia công từ một hợp kim thô."),
            ("CRA05", "Lõi năng lượng", ItemCategory.Crafted, "R07", 0, "Mài từ đá năng lượng, lắp vào quả cầu năng lượng."),
            ("RARE01", "Huy hiệu làng", ItemCategory.Rare, "", 0, "Tùy chọn; đặt lên kệ."),
            ("RARE02", "Lõi công cụ cũ", ItemCategory.Rare, "", 0, "Tùy chọn; đổi một nâng cấp công cụ."),
            ("RARE03", "Mảnh tinh thể ánh sáng", ItemCategory.Rare, "", 0, "Tùy chọn; trưng bày."),
            ("RARE04", "Mô hình bánh răng cổ", ItemCategory.Rare, "", 0, "Tùy chọn; trang trí."),
        };

        [MenuItem("SevenDays/Build/Item Data")]
        public static void Build()
        {
            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
            var list = new System.Collections.Generic.List<ItemDefinition>();
            foreach (var it in Items)
            {
                string path = $"{Folder}/Item_{it.id}.asset";
                var def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (def == null) { def = ScriptableObject.CreateInstance<ItemDefinition>(); AssetDatabase.CreateAsset(def, path); }
                var so = new SerializedObject(def);
                so.FindProperty("id").stringValue = it.id;
                so.FindProperty("displayName").stringValue = it.name;
                so.FindProperty("category").enumValueIndex = (int)it.cat;
                so.FindProperty("description").stringValue = it.desc;
                so.FindProperty("minimumUnits").intValue = it.min;
                var tasks = so.FindProperty("relatedTasks");
                var split = string.IsNullOrEmpty(it.tasks) ? new string[0] : it.tasks.Split(',');
                tasks.arraySize = split.Length;
                for (int i = 0; i < split.Length; i++) tasks.GetArrayElementAtIndex(i).stringValue = split[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(def);
                list.Add(def);
            }

            string catPath = $"{Folder}/ItemCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(catPath);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<ItemCatalog>(); AssetDatabase.CreateAsset(catalog, catPath); }
            var cso = new SerializedObject(catalog);
            var arr = cso.FindProperty("items");
            arr.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Nối vào GameRoot (Persistent) rồi lưu scene.
            var scene = EditorSceneManager.OpenScene(PersistentSceneBuilder.PersistentPath, OpenSceneMode.Single);
            catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(catPath);   // NewScene có thể gỡ asset chưa tham chiếu
            var root = Object.FindFirstObjectByType<GameRoot>();
            if (root == null) { Debug.LogError("[ItemDataBuilder] Không thấy GameRoot trong Persistent."); return; }
            var rso = new SerializedObject(root);
            rso.FindProperty("itemCatalog").objectReferenceValue = catalog;
            rso.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[ItemDataBuilder] {list.Count} vật phẩm + catalog, đã nối GameRoot và lưu Persistent.");
        }
    }
}
