using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Samosawala
{
    /// <summary>
    /// Bakes a NavMesh at startup from every NavStatic box in the scene, using Unity's
    /// built-in NavMeshBuilder. No extra package and no pre-baked asset needed, so the
    /// project opens and runs straight away.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class RuntimeNavMesh : MonoBehaviour
    {
        public Vector3 boundsCenter = Vector3.zero;
        public Vector3 boundsSize = new Vector3(60f, 12f, 60f);

        NavMeshDataInstance _instance;
        public bool IsBuilt { get; private set; }

        void Awake() => Build();

        public void Build()
        {
            var sources = new List<NavMeshBuildSource>();
            foreach (var ns in FindObjectsByType<NavStatic>(FindObjectsSortMode.None))
            {
                var box = ns.GetComponent<BoxCollider>();
                if (box == null || !box.enabled) continue;
                var t = box.transform;
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.TRS(t.TransformPoint(box.center), t.rotation, Vector3.one),
                    size = Vector3.Scale(box.size, t.lossyScale),
                    area = 0
                });
            }

            var settings = NavMesh.GetSettingsByID(0);
            var bounds = new Bounds(boundsCenter, boundsSize);
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data == null)
            {
                Debug.LogError("[Samosawala] NavMesh build failed.");
                return;
            }
            _instance = NavMesh.AddNavMeshData(data);
            IsBuilt = true;
        }

        void OnDestroy()
        {
            if (_instance.valid) _instance.Remove();
        }
    }
}
