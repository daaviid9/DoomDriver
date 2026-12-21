using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.Traffic
{
    /// <summary>Pools traffic car GameObjects. Decides nothing about where or when cars appear.</summary>
    public class TrafficSpawner : MonoBehaviour
    {
        [SerializeField] private TrafficVehicle[] carPrefabs;

        [Tooltip("Height (Y) of the road surface.")]
        [SerializeField] private float spawnY = -0.5f;

        [Tooltip("Instances of every car created up front, so driving never causes an Instantiate hitch.")]
        [SerializeField, Range(0, 6)] private int prewarmPerPrefab = 2;

        // Both lists share the pool index.
        private readonly List<TrafficVehicle> prefabOfPool = new List<TrafficVehicle>();
        private readonly List<Stack<TrafficVehicle>> pools = new List<Stack<TrafficVehicle>>();
        private int nextSpawnGroupId = -1;

        public bool HasCars => pools.Count > 0;

        private void Awake()
        {
            if (carPrefabs == null) return;
            for (int i = 0; i < carPrefabs.Length; i++)
            {
                if (carPrefabs[i] == null)
                {
                    Debug.LogWarning($"[TrafficSpawner] Car prefab {i} is missing. Skipping it.", this);
                    continue;
                }

                pools.Add(new Stack<TrafficVehicle>());
                prefabOfPool.Add(carPrefabs[i]);
                for (int n = 0; n < prewarmPerPrefab; n++) Release(Create(pools.Count - 1));
            }
        }

        /// <summary>Takes a random car from the pool. It stays inactive until Activate is called.</summary>
        public TrafficVehicle Rent()
        {
            if (pools.Count == 0) return null;
            int index = Random.Range(0, pools.Count);
            return pools[index].Count > 0 ? pools[index].Pop() : Create(index);
        }

        public void Activate(TrafficVehicle vehicle)
        {
            // Obstacles count their groups up from 1, cars count down from -1: ids never collide.
            vehicle.Activate(nextSpawnGroupId--);
        }

        public void Release(TrafficVehicle vehicle)
        {
            if (vehicle == null) return;
            vehicle.gameObject.SetActive(false);
            pools[vehicle.PoolIndex].Push(vehicle);
        }

        private TrafficVehicle Create(int poolIndex)
        {
            TrafficVehicle vehicle = Instantiate(prefabOfPool[poolIndex], new Vector3(0f, spawnY, -1000f), Quaternion.identity, transform);
            vehicle.Initialize(poolIndex, spawnY);
            vehicle.gameObject.SetActive(false);
            return vehicle;
        }
    }
}
