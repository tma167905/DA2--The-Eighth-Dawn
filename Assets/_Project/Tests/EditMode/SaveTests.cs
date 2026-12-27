using System.IO;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Save;
using UnityEngine;

namespace SevenDays.Tests.EditMode
{
    public class SaveTests
    {
        string _dir, _file;

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "sd_save_" + System.Guid.NewGuid().ToString("N")); _file = Path.Combine(_dir, "save.json"); }
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static SaveData Sample(int day) => new SaveData { Day = day, Phase = (int)DayPhase.Night, PhaseRemaining = 42.5f, AreaId = "A01", PlayerX = 1, PlayerY = 2, PlayerZ = 3, PlayerYaw = 90, PlacementSeed = 777, Flags = { "Picked_X", "R05Completed" } };

        [Test]
        public void WriteRead_RoundTrips()
        {
            var st = new SaveFileStore(_file);
            Assert.IsTrue(st.Write(Sample(3)));
            var d = st.Read();
            Assert.AreEqual(3, d.Day);
            Assert.AreEqual(42.5f, d.PhaseRemaining, 0.001f);
            Assert.AreEqual("A01", d.AreaId);
            Assert.AreEqual(777, d.PlacementSeed);
            CollectionAssert.AreEquivalent(new[] { "Picked_X", "R05Completed" }, d.Flags);
        }

        [Test]
        public void CorruptMain_FallsBackToBackup()
        {
            var st = new SaveFileStore(_file);
            st.Write(Sample(2));
            st.Write(Sample(4));              // bản 2 thành .bak
            File.WriteAllText(_file, "{ hỏng");
            Assert.AreEqual(2, st.Read().Day);
        }

        [Test]
        public void LeftoverTmp_FromCrashMidWrite_DoesNotAffectMain()
        {
            var st = new SaveFileStore(_file);
            st.Write(Sample(5));
            File.WriteAllText(_file + ".tmp", "{ nửa chừng");       // mô phỏng tắt đột ngột khi đang ghi .tmp
            Assert.AreEqual(5, st.Read().Day);
            Assert.IsTrue(st.Write(Sample(6)));                      // ghi tiếp bình thường, không vướng .tmp cũ
            Assert.AreEqual(6, st.Read().Day);
        }

        [Test]
        public void NewerVersion_Rejected()
        {
            var st = new SaveFileStore(_file);
            Directory.CreateDirectory(_dir);
            File.WriteAllText(_file, JsonUtility.ToJson(new SaveData { Version = 999, Day = 1 }));
            Assert.IsNull(st.Read());
        }

        [TestCase("")]
        [TestCase("{ hỏng")]
        [TestCase("{\"Version\":999,\"Day\":1}")]
        public void DamagedFile_WithoutBackup_IsNotValid(string content)
        {
            var st = new SaveFileStore(_file);
            Directory.CreateDirectory(_dir);
            File.WriteAllText(_file, content);
            Assert.IsTrue(st.Exists);
            Assert.IsFalse(st.HasValid);
            st.Write(Sample(2));
            Assert.IsTrue(st.HasValid);
        }

        [Test]
        public void NoFile_ReadsNull_Delete_Ok()
        {
            var st = new SaveFileStore(_file);
            Assert.IsNull(st.Read());
            st.Write(Sample(1));
            st.Delete();
            Assert.IsFalse(st.Exists);
        }

        [Test]
        public void Mapper_CaptureApply_RestoresTimeFlagsSeed_AndContinueDoesNotRerollSeed()
        {
            var t = new TimeManager(); t.ConfirmDayOpening(); t.Tick(100f, true);
            var w = new WorldState(); w.Set(new FlagId("R05Completed"));
            var seed = new PlacementSeed(4242);
            var inv = new Inventory(); inv.Add(new ItemId("MAT01"), 2); inv.Add(new ItemId("CRA03"), 1, "N");
            var data = SaveMapper.Capture(t, w, seed, inv, "A02", new Vector3(5, 0, 6), 30f);

            var t2 = new TimeManager(); var w2 = new WorldState(); var seed2 = PlacementSeed.NewRandom(); var inv2 = new Inventory();
            SaveMapper.Apply(data, t2, w2, seed2, inv2);
            Assert.AreEqual(2, inv2.Count(new ItemId("MAT01")));
            Assert.AreEqual(1, inv2.Count(new ItemId("CRA03"), "N"));
            Assert.AreEqual(t.Day, t2.Day);
            Assert.AreEqual(t.Phase, t2.Phase);
            Assert.AreEqual(t.PhaseRemaining, t2.PhaseRemaining, 0.001f);
            Assert.IsTrue(w2.IsSet(new FlagId("R05Completed")));
            Assert.AreEqual(4242, seed2.Value);
            Assert.AreEqual(SeededPlacement.Choose(4242, "G", 3), SeededPlacement.Choose(seed2.Value, "G", 3));
            Assert.AreEqual("A02", data.AreaId);
        }
    }
}
