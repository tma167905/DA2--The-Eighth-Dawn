using System.Linq;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using UnityEditor;

namespace SevenDays.Tests.EditMode
{
    public class CraftTests
    {
        static CraftRules.Recipe Get(string output, bool fine) => CraftRules.All.Single(r => r.Output == output && r.Fine == fine);

        [Test]
        public void Craft_ConsumesAlloy_AndFineGivesVariant()
        {
            var inv = new Inventory(); var w = new WorldState();
            Assert.IsFalse(CraftRules.TryCraft(inv, w, Get("CRA01", false)));
            inv.Add(new ItemId("MAT01"), 3);
            Assert.IsTrue(CraftRules.TryCraft(inv, w, Get("CRA01", false)));
            Assert.IsTrue(CraftRules.TryCraft(inv, w, Get("CRA02", true)));
            Assert.AreEqual(0, inv.Count(new ItemId("MAT01")));
            Assert.AreEqual(1, inv.Count(new ItemId("CRA02"), CraftQuality.Fine));
        }

        [Test]
        public void Craft_RefusesDuplicates_SoAlloyNeverRunsOut()
        {
            var inv = new Inventory(); var w = new WorldState();
            inv.Add(new ItemId("MAT01"), 3);
            Assert.IsTrue(CraftRules.TryCraft(inv, w, Get("CRA02", false)));
            Assert.IsFalse(CraftRules.TryCraft(inv, w, Get("CRA02", true)), "Đã có bánh răng");
            inv.TryConsume(new[] { new ItemStack(new ItemId("CRA02"), 1) }); w.Set(new FlagId("R03Completed"));
            Assert.IsFalse(CraftRules.TryCraft(inv, w, Get("CRA02", false)), "Đã lắp xong");
            Assert.AreEqual(2, inv.Count(new ItemId("MAT01")));
        }

        /// <summary>Đi hết lượt chơi bằng đúng đồ nhặt được và đồ Felix đưa: không thiếu, không thừa món chính nào.</summary>
        [Test]
        public void FullRun_PickupsAndGifts_AreExactlyEnoughFor12Repairs()
        {
            var w = new WorldState(); var bus = new EventBus(); var inv = new Inventory(); var know = new KnowledgeState(w);
            w.Changed += (f, v) => bus.Publish(new FlagChanged(f, v));
            inv.Changed += (id, d) => bus.Publish(new InventoryChanged(id, d));
            var m = new MachineState(w, AssetDatabase.LoadAssetAtPath<RepairCatalog>("Assets/_Project/Data/Repair/RepairCatalog.asset").Tasks);
            foreach (var b in new[] { "BOOK01", "BOOK02", "BOOK03" }) know.UnlockBook(new BookId(b));
            using (new GiftBinder(bus, w, inv))
            {
                // Phế liệu yếu không lấy được; ở bãi đá chỉ cần một mẫu đạt (GDD v3.4 §3.3).
                foreach (var e in AssetDatabase.LoadAssetAtPath<PickupGroupCatalog>("Assets/_Project/Data/Items/PickupGroupCatalog.asset").Entries)
                {
                    if (e.strength > 0 && !AlloyTest.Passes(e.strength)) continue;
                    if (e.item == "MAT04" && e.variant != "E") continue;
                    inv.Add(new ItemId(e.item), e.amount, e.variant);
                }
                w.Set(VillageFlags.Q01Done); w.Set(VillageFlags.Q02Done); w.Set(GiftFlags.Oil);
                Assert.IsTrue(CraftRules.TryCraft(inv, w, Get("CRA02", false))); Assert.IsTrue(CraftRules.TryCraft(inv, w, Get("CRA01", false)));
                foreach (var id in new[] { "R05", "R17", "R03", "R02", "R01", "R18", "R19", "R20", "R04", "R06", "R07", "R08" })
                {
                    m.Begin(id);
                    Assert.IsTrue(m.TryComplete(id, inv, know, out var miss, id == "R06" ? "E" : null), id + ": " + string.Join("; ", miss));
                }
            }
            Assert.AreEqual(100f, m.ProgressPercent(), 0.001f);
            Assert.AreEqual(0, inv.Stacks().Count(), "Không dư vật tư");
        }
    }
}
