using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// Marks static level geometry (floor, counter, walls, buildings) that the runtime
    /// NavMesh is baked from. Props are left out on purpose so they stay dynamic.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class NavStatic : MonoBehaviour { }
}
