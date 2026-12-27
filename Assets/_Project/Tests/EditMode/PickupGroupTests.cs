using System.Collections.Generic;
using NUnit.Framework;
using SevenDays.Data;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using SevenDays.Core;

namespace SevenDays.Tests.EditMode
{
    /// <summary>Kiểm dữ liệu đã dựng (cần chạy menu Item Data + Maps trước): đủ vật tư cho 12 việc sửa, mỗi nhóm ≥2 ứng viên (ít nhất một vị trí khả dụng).</summary>
    public class PickupGroupTests
    {
        const string CatPath = "Assets/_Project/Data/Items/PickupGroupCatalog.asset";
        const string ItemCatPath = "Assets/_Project/Data/Items/ItemCatalog.asset";

        // Đồ Felix đưa hoặc đổi (GiftBinder), không nhặt được.
        static readonly Dictionary<string, int> FromFelix = new Dictionary<string, int> { { "MAT01", 1 }, { "COM03", 2 }, { "CON01", 1 }, { "CON02", 1 } };

        [Test]
        public void Catalog_CoversMinimumUnits_ForEveryItem()
        {
            var pick = AssetDatabase.LoadAssetAtPath<PickupGroupCatalog>(CatPath);
            var items = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatPath);
            Assert.IsNotNull(pick); Assert.IsNotNull(items);
            var sum = new Dictionary<string, int>();
            // Phế liệu yếu không lấy được (§3.3 bậc 3); bốn mẫu đá là bốn lựa chọn cho một viên (bậc 5).
            foreach (var e in pick.Entries)
            {
                if (e.strength > 0 && !AlloyTest.Passes(e.strength)) continue;
                sum.TryGetValue(e.item, out var n); sum[e.item] = n + e.amount;
            }
            foreach (var it in items.Items)
            {
                if (it.MinimumUnits == 0) continue;                  // vật phẩm tùy chọn
                FromFelix.TryGetValue(it.Id, out var gift);
                int expect = it.MinimumUnits - gift;
                sum.TryGetValue(it.Id, out var got);
                if (it.Id == "MAT04") Assert.AreEqual(4, got, "Bốn mẫu đá A, B, D, E");
                else Assert.AreEqual(expect, got, $"Số đơn vị nhặt được của {it.Id}");
            }
            int main = 0;
            foreach (var it in items.Items)
                if (it.Category == ItemCategory.Material || it.Category == ItemCategory.Component || it.Category == ItemCategory.Consumable) main += it.MinimumUnits;
            Assert.AreEqual(9, main, "6 loại chính / 9 đơn vị (GDD v3.4 §3.3)");
        }

        [Test]
        public void Scenes_EveryCatalogGroupHasCandidates_AndIsInItsOwnArea()
        {
            var pick = AssetDatabase.LoadAssetAtPath<PickupGroupCatalog>(CatPath);
            var found = new Dictionary<string, int>();
            foreach (var area in new[] { "A01" })
            {
                var sc = EditorSceneManager.OpenScene($"Assets/_Project/Scenes/Area_{area}.unity", OpenSceneMode.Additive);
                try
                {
                    foreach (var a in AnchorQuery.Find(sc, AnchorKind.PickupCandidate))
                    {
                        if (string.IsNullOrEmpty(a.Group)) continue;
                        Assert.IsTrue(a.Group.StartsWith(area + "_"), $"{a.Group} nằm sai khu {area}");
                        found.TryGetValue(a.Group, out var n); found[a.Group] = n + 1;
                    }
                }
                finally { EditorSceneManager.CloseScene(sc, true); }
            }
            foreach (var e in pick.Entries)
            {
                Assert.IsTrue(found.ContainsKey(e.group), "Thiếu nhóm trong scene: " + e.group);
                Assert.That(found[e.group], Is.InRange(e.strength > 0 || e.item == "MAT04" ? 1 : 2, 3), "Số ứng viên của " + e.group);   // phế liệu và mẫu đá đặt cố định
            }
        }

        [Test]
        public void AuxNightOnly_IsAUX01()
        {
            var pick = AssetDatabase.LoadAssetAtPath<PickupGroupCatalog>(CatPath);
            foreach (var e in pick.Entries) Assert.AreEqual(e.item == "AUX01", e.nightOnly, e.group);
        }
    }
}
