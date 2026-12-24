using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// Adds Chaos when this object hits the floor hard (dropped plates, knocked-over
    /// bottles and stools, samosas on the ground) and plays an impact sound on any hit.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ImpactChaos : MonoBehaviour
    {
        public float chaosAmount = 4f;
        public string messLabel = "Mess!";
        public float minImpactSpeed = 2.2f;
        public float cooldown = 2f;
        [Tooltip("Use a glassy clink instead of a thud (plates, bottles).")]
        public bool clinkSound;
        public AudioClip impactClip;

        float _lastChaos = -999f;
        float _lastSound = -999f;
        float _spawnTime;

        void Start()
        {
            _spawnTime = Time.time;
            if (impactClip == null) impactClip = clinkSound ? Sfx.Clink : Sfx.Thud;
        }

        void OnCollisionEnter(Collision c)
        {
            float speed = c.relativeVelocity.magnitude;
            if (Time.time - _spawnTime < 1.0f) return; // ignore settling at start

            if (speed > 1.2f && Time.time - _lastSound > 0.12f)
            {
                _lastSound = Time.time;
                Sfx.PlayAt(impactClip, transform.position, Mathf.Clamp01(speed / 8f));
            }

            if (speed < minImpactSpeed) return;
            if (c.collider.GetComponentInParent<Floor>() == null) return;
            if (Time.time - _lastChaos < cooldown) return;

            _lastChaos = Time.time;
            Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            Fx.Dust(p, Mathf.Clamp(speed / 4f, 0.6f, 1.6f));
            GameManager.Instance?.AddChaos(chaosAmount, messLabel, transform.position, GameManager.ChaosKind.Mess);
        }
    }
}
