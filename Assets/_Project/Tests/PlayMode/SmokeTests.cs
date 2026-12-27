using NUnit.Framework;
using SevenDays.Core;

namespace SevenDays.Tests.PlayMode
{
    public class SmokeTests
    {
        [TestCase(GameLayers.Player)]
        [TestCase(GameLayers.Npc)]
        [TestCase(GameLayers.Interactable)]
        [TestCase(GameLayers.Portal)]
        [TestCase(GameLayers.WorldGeometry)]
        [TestCase(GameLayers.Anchor)]
        public void GameLayers_ExistInTagManager(string layerName)
        {
            Assert.GreaterOrEqual(UnityEngine.LayerMask.NameToLayer(layerName), 0, $"Thiếu layer {layerName}");
        }
    }
}
