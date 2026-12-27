using UnityEngine;

namespace SevenDays.Presentation.World
{
    /// <summary>Điểm xuất hiện của người chơi trong một khu (Anchor). Id tra theo AreaDefinition.DefaultSpawnId hoặc cổng.</summary>
    public sealed class SpawnPoint : MonoBehaviour
    {
        [SerializeField] string spawnId = "Spawn_Default";
        public string SpawnId => spawnId;
    }
}
