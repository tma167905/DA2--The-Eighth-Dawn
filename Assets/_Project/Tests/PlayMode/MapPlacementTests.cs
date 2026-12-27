#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using SevenDays.Presentation.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SevenDays.Tests.PlayMode
{
    public class MapPlacementTests
    {
        Scene area;
        GameObject host;
        ServiceRegistry previous;
        TimeManager clock;
        WorldState world;
        PlacementSeed seed;
        PickupGroupCatalog catalog;
        PlacementResolver resolver;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previous = GameContext.Services;
            var services = new ServiceRegistry();
            catalog = AssetDatabase.LoadAssetAtPath<PickupGroupCatalog>("Assets/_Project/Data/Items/PickupGroupCatalog.asset");
            clock = new TimeManager();
            seed = new PlacementSeed(0);
            services.Register(clock);
            services.Register(seed);
            services.Register(catalog);
            services.Register(new EventBus());
            world = new WorldState();
            services.Register(world);
            GameContext.Set(services);
            host = new GameObject("Placement test");
            resolver = host.AddComponent<PlacementResolver>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (area.IsValid() && area.isLoaded) yield return SceneManager.UnloadSceneAsync(area);
            Object.Destroy(host);
            yield return null;
            GameContext.Set(previous);
        }

        [UnityTest] public IEnumerator Base() => CheckMap("BASE", new string[0], 0);
        [UnityTest] public IEnumerator Settlement() => CheckMap("A01", new[] { "NPC01", "NPC02" }, 12);

        IEnumerator CheckMap(string id, string[] expectedNpcs, int expectedGroups)
        {
            string sceneName = "Area_" + id;
            yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            area = SceneManager.GetSceneByName(sceneName);
            var roots = area.GetRootGameObjects();
            var npcs = roots.SelectMany(r => r.GetComponentsInChildren<NpcPlacement>(true)).ToArray();
            CollectionAssert.AreEquivalent(expectedNpcs, npcs.Select(n => n.NpcId).ToArray());
            var entries = catalog.Entries.Where(e => e.group.StartsWith(id + "_")).ToArray();
            Assert.AreEqual(expectedGroups, entries.Length);

            foreach (var phase in new[] { DayPhase.Day, DayPhase.Night })
            {
                var snapshot = clock.Snapshot();
                snapshot.Phase = phase;
                clock.Restore(snapshot);
                seed.Restore(1234);
                resolver.Refresh();
                yield return null;
                yield return null;
                foreach (var npc in npcs)
                {
                    bool night = phase == DayPhase.Night;
                    var anchors = AnchorQuery.Find(area, night ? AnchorKind.NpcNightPoint : AnchorKind.NpcDayPoint, npc.NpcId);
                    Assert.AreEqual(1, anchors.Count, npc.NpcId);
                    Assert.IsTrue(WorldStandingPosition.TryFind(anchors[0].transform.position, 4f, out var feet), npc.NpcId);
                    Assert.AreEqual(night, npc.IsAtNightPoint, npc.NpcId);
                    Assert.Less(Vector2.Distance(new Vector2(feet.x, feet.z), new Vector2(npc.transform.position.x, npc.transform.position.z)), 0.02f, npc.NpcId);
                }
                var pickups = roots.SelectMany(r => r.GetComponentsInChildren<PickupPoint>()).ToArray();
                CollectionAssert.AreEquivalent(entries.Select(e => e.group).ToArray(), pickups.Select(p => p.PointId).ToArray());
                foreach (var pickup in pickups)
                {
                    var entry = entries.Single(e => e.group == pickup.PointId);
                    var anchor = resolver.Chosen(entry.group);
                    Assert.AreEqual("CandMarker_" + anchor.Id, pickup.name);
                    Assert.IsTrue(WorldStandingPosition.TryFind(anchor.transform.position, 6f, out var feet), anchor.Id);
                    Assert.Less(Vector3.Distance(feet + Vector3.up * 0.26f, pickup.transform.position), 0.02f, anchor.Id);
                    bool visible = !entry.nightOnly || phase == DayPhase.Night;
                    bool locked = !string.IsNullOrEmpty(entry.requireFlag);   // bãi đá: thấy được nhưng chưa lấy được; kho: chưa mở thì chưa thấy (BUG-09)
                    if (entry.requireFlag == VillageFlags.ShedOpened.Value)
                    {
                        Assert.IsFalse(pickup.GetComponent<Collider>().enabled, anchor.Id);
                        Assert.IsFalse(pickup.CanInteract(out _), anchor.Id);
                        world.Set(VillageFlags.ShedOpened);
                        yield return null;
                        Assert.IsTrue(pickup.CanInteract(out _), anchor.Id);
                        world.Clear(VillageFlags.ShedOpened);
                        yield return null;
                        visible = false;
                    }
                    Assert.AreEqual(visible && !locked, pickup.CanInteract(out _), anchor.Id);
                    Assert.AreEqual(visible, pickup.GetComponent<Collider>().enabled, anchor.Id);
                    Assert.AreEqual(visible, pickup.transform.Find("ItemVisual").gameObject.activeInHierarchy, anchor.Id);
                    if (phase == DayPhase.Night && !locked)
                    {
                        pickup.Interact();
                        if (entry.strength > 0) pickup.Interact();   // quét rồi mới lấy
                        Assert.AreEqual(pickup.Takeable, pickup.IsPicked, anchor.Id);
                    }
                }
            }
        }
    }
}
#endif
