using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Samosawala
{
    /// <summary>
    /// Spawns customers, assigns them queue slots in front of the counter and moves the
    /// line forward whenever someone is served or storms off.
    /// </summary>
    public class CustomerQueue : MonoBehaviour
    {
        [Tooltip("Queue positions, front of the line first.")]
        public Transform[] slots;
        public Transform spawnPoint;
        public Transform exitPoint;
        public Material customerMaterial;
        public int maxCustomers = 4;
        [Tooltip("Seconds between customers at the start of the round.")]
        public float spawnInterval = 4f;
        [Tooltip("Seconds between customers at the end of the round / during rush hour.")]
        public float rushSpawnInterval = 1.8f;
        public float firstSpawnDelay = 0.5f;
        [Range(0f, 1f)] public float vipChance = 0.12f;
        [Range(0f, 1f)] public float rushVipChance = 0.3f;

        readonly List<CustomerNPC> _line = new List<CustomerNPC>();
        readonly List<CustomerNPC> _all = new List<CustomerNPC>();
        float _timer;

        public IReadOnlyList<CustomerNPC> Line => _line;
        public IReadOnlyList<CustomerNPC> All => _all;

        /// <summary>The customer at the front of the line, only once they have reached the counter.</summary>
        public CustomerNPC FrontCustomerReady
        {
            get
            {
                if (_line.Count == 0) return null;
                var c = _line[0];
                return c != null && c.AtSlot && c.State == CustomerNPC.Mood.Waiting ? c : null;
            }
        }

        void Start() => _timer = spawnInterval - firstSpawnDelay;

        void Update()
        {
            _line.RemoveAll(c => c == null);
            _all.RemoveAll(c => c == null);

            var gm = GameManager.Instance;
            float intensity = gm != null ? gm.Intensity01 : 0f;
            bool rush = gm != null && gm.IsRushHour;
            // Fewer customers before the round starts, a full line in rush hour.
            int cap = gm != null && !gm.IsPlaying ? 2 : rush ? maxCustomers : Mathf.Min(maxCustomers, 3);
            if (_line.Count >= Mathf.Min(cap, slots.Length)) return;
            _timer += Time.deltaTime;
            float interval = rush ? rushSpawnInterval : Mathf.Lerp(spawnInterval, rushSpawnInterval, intensity);
            if (_timer < interval) return;
            _timer = 0f;
            Spawn();
        }

        void Spawn()
        {
            if (!NavMesh.SamplePosition(spawnPoint.position, out var hit, 3f, NavMesh.AllAreas))
            {
                Debug.LogWarning("[Samosawala] Spawn point is not on the NavMesh.");
                return;
            }

            var go = new GameObject("Customer");
            go.transform.position = hit.position;

            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.8f;
            col.radius = 0.32f;
            col.center = new Vector3(0f, 0.9f, 0f);

            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true; // NavMeshAgent moves it; kinematic body still reports hits

            go.AddComponent<NavMeshAgent>();
            var npc = go.AddComponent<CustomerNPC>();
            var gm = GameManager.Instance;
            float intensity = gm != null ? gm.Intensity01 : 0f;
            bool rush = gm != null && gm.IsRushHour;
            bool vip = gm != null && gm.IsPlaying && Random.value < (rush ? rushVipChance : vipChance);
            // Orders grow over the round: mostly 1 early on, up to 3 later.
            float r = Random.value + intensity * 0.6f;
            int order = r > 1.2f ? 3 : r > 0.65f ? 2 : 1;
            // Patience shrinks as the round heats up.
            float patienceScale = Mathf.Lerp(1.1f, 0.75f, intensity);
            npc.Init(this, customerMaterial, exitPoint.position, vip, order, patienceScale);

            _line.Add(npc);
            _all.Add(npc);
            RefreshSlots();
        }

        void RefreshSlots()
        {
            for (int i = 0; i < _line.Count; i++)
                if (_line[i] != null) _line[i].GoToSlot(slots[Mathf.Min(i, slots.Length - 1)].position);
        }

        public void NotifyLeaving(CustomerNPC npc)
        {
            if (_line.Remove(npc)) RefreshSlots();
        }

        public void NotifyGone(CustomerNPC npc)
        {
            _line.Remove(npc);
            _all.Remove(npc);
        }
    }
}
