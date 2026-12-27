using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public class KnowledgeTests
    {
        [Test]
        public void UnlockBook_IsIdempotent_AndSurvivesWorldStateRestore()
        {
            var w = new WorldState(); var k = new KnowledgeState(w);
            Assert.IsFalse(k.HasBook(new BookId("BOOK01")));
            Assert.IsTrue(k.UnlockBook(new BookId("BOOK01")));
            Assert.IsFalse(k.UnlockBook(new BookId("BOOK01")));
            var w2 = new WorldState(); w2.Restore(w.Snapshot());
            Assert.IsTrue(new KnowledgeState(w2).HasBook(new BookId("BOOK01")));
        }

        [Test]
        public void Fragments_CountOnceEach_UpToThree()
        {
            var k = new KnowledgeState(new WorldState());
            k.Learn(new ClueId("L01")); k.Learn(new ClueId("L01")); k.Learn(new ClueId("L03")); k.Learn(new ClueId("CL01"));
            Assert.AreEqual(2, k.FragmentsFound());
        }

        [Test]
        public void EmptyIds_AreIgnored()
        {
            var k = new KnowledgeState(new WorldState());
            Assert.IsFalse(k.UnlockBook(default)); Assert.IsFalse(k.Learn(default));
        }

        [Test]
        public void Book01Asset_HasExactlyOneCorrectOption_AndAppendixL01()
        {
            var b = UnityEditor.AssetDatabase.LoadAssetAtPath<BookDefinition>("Assets/_Project/Data/Books/Book_BOOK01.asset");
            Assert.IsNotNull(b, "Chạy menu Build/Maps trước");
            Assert.That(b.Options.Length, Is.InRange(2, 3));
            Assert.That(b.CorrectIndex, Is.InRange(0, b.Options.Length - 1));
            Assert.IsNotNull(b.Document, "Chạy menu Build/Sách hướng dẫn trước");
            Assert.AreEqual(KnowledgeState.ClueFlag(new ClueId("L01")).Value, b.Document.ReadFlag);
        }

        [Test]
        public void GuideBooks_AreThreeFlippableBooks_WithoutInternalCodes()
        {
            var story = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryCatalog>("Assets/_Project/Data/Story/StoryCatalog.asset");
            CollectionAssert.AreEqual(new[] { "BOOK01", "BOOK02", "BOOK03" }, System.Array.ConvertAll(story.GuideBooks, d => d.Id));
            foreach (var d in story.GuideBooks)
            {
                Assert.IsTrue(d.IsBook, d.Id); Assert.IsNotEmpty(d.BagNote, d.Id); Assert.Greater(d.Pages.Length, 3, d.Id);
                foreach (var p in d.Pages)
                    StringAssert.DoesNotMatch(@"\b(R|M|L|BOOK|MAT|CRA|COM|CON)\d\d\b", p.heading + " " + p.body, d.Id);
            }
        }

        [Test]
        public void Symptoms_CoverEveryTaskThePlayerMustDo()
        {
            var repairs = UnityEditor.AssetDatabase.LoadAssetAtPath<RepairCatalog>("Assets/_Project/Data/Repair/RepairCatalog.asset");
            foreach (var t in repairs.Tasks)
                Assert.AreEqual(!t.preInstalled, System.Array.Exists(RepairSymptoms.All, s => s.task == t.id && s.module == t.module), t.id);
        }
    }
}
