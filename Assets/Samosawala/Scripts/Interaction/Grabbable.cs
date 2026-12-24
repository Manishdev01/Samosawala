using UnityEngine;

namespace Samosawala
{
    /// <summary>Marks a rigidbody as something the player can pick up, place and throw.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Grabbable : MonoBehaviour
    {
        public string displayName = "Prop";
        [Tooltip("Preferred distance from the camera while held.")]
        public float holdDistance = 1.4f;

        public Rigidbody Body { get; private set; }
        public bool IsHeld { get; set; }
        /// <summary>Time the object was last thrown, used to tell throws from accidental bumps.</summary>
        public float LastThrownTime { get; set; } = -999f;

        public bool RecentlyThrown => Time.time - LastThrownTime < 2.5f;

        void Awake() => Body = GetComponent<Rigidbody>();

        public virtual string Describe() => displayName;
    }
}
