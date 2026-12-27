using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using UnityEditor;
using UnityEngine;

namespace SevenDays.Tests.EditMode
{
    public class HybridArtTests
    {
        [Test]
        public void ActivePickups_UseTwoTrianglesAndNoExtraColliders()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PickupGroupCatalog>("Assets/_Project/Data/Items/PickupGroupCatalog.asset");
            var factory = new ItemVisualFactory();
            foreach (var e in catalog.Entries)
            {
                Assert.IsNotNull(HybridArt.Get(e.item),e.item);
                var root = factory.Create(e.item);
                try
                {
                    Assert.AreEqual(0,root.GetComponentsInChildren<Collider>().Length);
                    var sprite = root.GetComponentInChildren<SpriteRenderer>();
                    Assert.IsNotNull(sprite,e.item);
                    Assert.AreEqual(6,sprite.sprite.triangles.Length,e.item);
                    Assert.AreEqual(0,root.GetComponentsInChildren<MeshFilter>().Length,e.item);
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        [Test]
        public void RecipesAndRepairBoards_HaveArt()
        {
            foreach (var recipe in CraftRules.All)
            {
                Assert.IsNotNull(HybridArt.Get(recipe.Input));
                Assert.IsNotNull(HybridArt.Get(recipe.Output));
            }
            foreach (string key in new[]{"M01","M02","M05","CRA05","COM03","COM04"})
                Assert.IsNotNull(HybridArt.Get(key),key);
        }

        [Test]
        public void DistanceMeshes_AreSmallerAndShareNearBounds()
        {
            var ids = AssetDatabase.FindAssets("t:Mesh",new[]{"Assets/_Project/HybridMeshes"});
            Assert.IsNotEmpty(ids);
            foreach (var guid in ids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith("_Near.asset")) continue;
                var near = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                var far = AssetDatabase.LoadAssetAtPath<Mesh>(path.Replace("_Near.asset","_Far.asset"));
                Assert.IsNotNull(far,path);
                Assert.AreEqual(near.bounds,far.bounds,path);
                Assert.Less(far.GetIndexCount(0),near.GetIndexCount(0),path);
            }
        }
    }
}