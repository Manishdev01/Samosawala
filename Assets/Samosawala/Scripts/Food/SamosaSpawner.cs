using System.Collections.Generic;
using UnityEngine;

namespace Samosawala
{
    /// <summary>Keeps the prep tray stocked with raw samosas.</summary>
    public class SamosaSpawner : MonoBehaviour
    {
        public Material samosaMaterial;
        public int keepOnTray = 3;
        public float trayRadius = 0.45f;
        public float refillInterval = 1.5f;

        readonly List<Samosa> _spawned = new List<Samosa>();
        float _timer;

        void Start()
        {
            for (int i = 0; i < keepOnTray; i++) Spawn(i);
        }

        void Update()
        {
            _spawned.RemoveAll(s => s == null);
            int onTray = 0;
            foreach (var s in _spawned)
                if (!s.IsHeld && s.State == Samosa.CookState.Raw &&
                    Vector3.Distance(s.transform.position, transform.position) < trayRadius)
                    onTray++;

            if (onTray >= keepOnTray) { _timer = 0f; return; }
            _timer += Time.deltaTime;
            if (_timer >= refillInterval)
            {
                _timer = 0f;
                Spawn(onTray);
            }
        }

        void Spawn(int index)
        {
            Vector3 offset = new Vector3((index - 1) * 0.17f, 0.12f, Random.Range(-0.05f, 0.05f));
            var s = Samosa.Create(transform.TransformPoint(offset), samosaMaterial);
            _spawned.Add(s);
        }
    }
}
