using System.Collections.Generic;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public class InventoryTests
    {
        static readonly ItemId MAT01 = new ItemId("MAT01"), MAT02 = new ItemId("MAT02"), CON01 = new ItemId("CON01");

        static IReadOnlyList<ItemStack> N(params ItemStack[] s) => s;

        [Test]
        public void Add_Stacks_ByIdAndVariant()
        {
            var inv = new Inventory();
            Assert.IsTrue(inv.Add(MAT01, 2));
            Assert.IsTrue(inv.Add(MAT01, 1));
            Assert.IsTrue(inv.Add(MAT01, 1, "B"));
            Assert.AreEqual(3, inv.Count(MAT01));
            Assert.AreEqual(1, inv.Count(MAT01, "B"));
            Assert.AreEqual(4, inv.TotalCount(MAT01));
        }

        [Test]
        public void Add_RejectsInvalid()
        {
            var inv = new Inventory();
            Assert.IsFalse(inv.Add(MAT01, 0));
            Assert.IsFalse(inv.Add(MAT01, -1));
            Assert.IsFalse(inv.Add(new ItemId(""), 1));
        }

        [Test]
        public void Consume_IsAllOrNothing()
        {
            var inv = new Inventory();
            inv.Add(MAT01, 2); inv.Add(MAT02, 1);
            Assert.IsFalse(inv.TryConsume(N(new ItemStack(MAT01, 2), new ItemStack(MAT02, 2))));
            Assert.AreEqual(2, inv.Count(MAT01));    // không trừ khoản nào khi thiếu một khoản
            Assert.AreEqual(1, inv.Count(MAT02));
            Assert.IsTrue(inv.TryConsume(N(new ItemStack(MAT01, 2), new ItemStack(MAT02, 1))));
            Assert.AreEqual(0, inv.Count(MAT01));
        }

        [Test]
        public void Consume_DuplicateLines_AreSummed()
        {
            var inv = new Inventory();
            inv.Add(MAT01, 2);
            Assert.IsFalse(inv.TryConsume(N(new ItemStack(MAT01, 2), new ItemStack(MAT01, 1))));
            Assert.AreEqual(2, inv.Count(MAT01));
        }

        [Test]
        public void Reserve_BlocksOthers_ReleaseRestores_CommitConsumes()
        {
            var inv = new Inventory();
            inv.Add(MAT01, 3);
            var need = N(new ItemStack(MAT01, 2));
            Assert.IsTrue(inv.TryReserve(need));
            Assert.AreEqual(3, inv.Count(MAT01));
            Assert.AreEqual(1, inv.Available(MAT01));
            Assert.IsFalse(inv.TryConsume(need), "phần giữ chỗ không được tiêu trực tiếp");
            Assert.IsFalse(inv.TryReserve(need), "không giữ chỗ trùng vượt số có");

            Assert.IsTrue(inv.Release(need));          // hủy mẻ: không mất vật tư
            Assert.AreEqual(3, inv.Available(MAT01));

            Assert.IsTrue(inv.TryReserve(need));
            Assert.IsTrue(inv.Commit(need));           // mẻ xong: trừ thật
            Assert.AreEqual(1, inv.Count(MAT01));
            Assert.AreEqual(0, inv.Reserved(MAT01));
            Assert.IsFalse(inv.Commit(need), "không chốt hai lần (không tiêu trùng)");
            Assert.AreEqual(1, inv.Count(MAT01));
        }

        [Test]
        public void Release_WithoutReservation_Fails()
        {
            var inv = new Inventory();
            inv.Add(MAT01, 2);
            Assert.IsFalse(inv.Release(N(new ItemStack(MAT01, 1))));
            Assert.AreEqual(2, inv.Available(MAT01));
        }

        [Test]
        public void SnapshotRestore_KeepsCountsVariantsAndReservations()
        {
            var inv = new Inventory();
            inv.Add(MAT01, 3); inv.Add(CON01, 1, "X");
            inv.TryReserve(N(new ItemStack(MAT01, 2)));
            var snap = inv.Snapshot();

            var inv2 = new Inventory();
            inv2.Restore(snap);
            Assert.AreEqual(3, inv2.Count(MAT01));
            Assert.AreEqual(2, inv2.Reserved(MAT01));
            Assert.AreEqual(1, inv2.Count(CON01, "X"));
            // Continue không nhân đôi: nạp lần hai ghi đè, không cộng dồn
            inv2.Restore(snap);
            Assert.AreEqual(3, inv2.Count(MAT01));
        }

        [Test]
        public void Restore_IgnoresCorruptLines_ClampsReserved()
        {
            var inv = new Inventory();
            inv.Restore(new List<SevenDays.Save.InventoryEntryDto>
            {
                null,
                new SevenDays.Save.InventoryEntryDto { Id = "", Count = 5 },
                new SevenDays.Save.InventoryEntryDto { Id = "MAT01", Count = -2 },
                new SevenDays.Save.InventoryEntryDto { Id = "MAT02", Count = 2, Reserved = 9 },
            });
            Assert.AreEqual(0, inv.Count(MAT01));
            Assert.AreEqual(2, inv.Count(MAT02));
            Assert.AreEqual(2, inv.Reserved(MAT02));
        }

        [Test]
        public void PickupBinder_AddsOnPickupEvent_AndDisposes()
        {
            var bus = new EventBus(); var inv = new Inventory();
            var binder = new InventoryPickupBinder(bus, inv);
            bus.Publish(new PickupCollected("p1", MAT01, 1));
            Assert.AreEqual(1, inv.Count(MAT01));
            binder.Dispose();
            bus.Publish(new PickupCollected("p2", MAT01, 1));
            Assert.AreEqual(1, inv.Count(MAT01));
        }

        [Test]
        public void Changed_FiresWithDelta()
        {
            var inv = new Inventory();
            int sum = 0;
            inv.Changed += (id, d) => sum += d;
            inv.Add(MAT01, 3);
            inv.TryConsume(N(new ItemStack(MAT01, 1)));
            Assert.AreEqual(2, sum);
        }
    }
}
