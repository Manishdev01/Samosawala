using System.Collections.Generic;
using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// The kadhai. A trigger volume over the oil: any samosa resting inside it cooks.
    /// Sizzle volume and the glow light follow how many samosas are frying.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Fryer : MonoBehaviour
    {
        public AudioSource sizzleSource;
        public Light glow;
        [Tooltip("Oil slows samosas down so they settle instead of bouncing out.")]
        public float oilDrag = 6f;

        readonly HashSet<Samosa> _inside = new HashSet<Samosa>();
        readonly Dictionary<Samosa, float> _origDrag = new Dictionary<Samosa, float>();
        float _baseGlow;
        ParticleSystem _bubbles, _steam, _flame;

        public IReadOnlyCollection<Samosa> Frying => _inside;

        void Start()
        {
            GetComponent<Collider>().isTrigger = true;
            if (sizzleSource != null)
            {
                sizzleSource.clip = Sfx.Sizzle;
                sizzleSource.loop = true;
                sizzleSource.volume = 0f;
                sizzleSource.spatialBlend = 1f;
                sizzleSource.Play();
            }
            if (glow != null) _baseGlow = glow.intensity;

            // Oil bubbles (small bright specks popping on the surface) and rising steam.
            _bubbles = Fx.Loop("OilBubbles", transform, new Vector3(0f, -0.07f, 0f), new Fx.Settings
            {
                colorA = new Color(1f, 0.85f, 0.45f, 0.9f), colorB = new Color(1f, 0.95f, 0.7f, 0.6f),
                sizeMin = 0.012f, sizeMax = 0.03f, speedMin = 0.05f, speedMax = 0.25f, lifeMin = 0.15f, lifeMax = 0.4f,
                gravity = 0.2f, rate = 6f, shapeRadius = 0.3f, coneAngle = 80f, additive = true, fadeOut = true, maxParticles = 150
            });
            var bShape = _bubbles.shape;
            bShape.radiusThickness = 1f;
            // Gas flame licking up around the kadhai.
            _flame = Fx.Loop("GasFlame", transform, new Vector3(0f, -0.2f, 0f), new Fx.Settings
            {
                colorA = new Color(1f, 0.55f, 0.15f, 0.9f), colorB = new Color(0.35f, 0.5f, 1f, 0.8f),
                sizeMin = 0.05f, sizeMax = 0.1f, speedMin = 0.15f, speedMax = 0.35f, lifeMin = 0.15f, lifeMax = 0.3f,
                gravity = -0.3f, rate = 60f, shapeRadius = 0.36f, coneAngle = 5f, additive = true, fadeOut = true, maxParticles = 80
            });
            var fShape = _flame.shape;
            fShape.radiusThickness = 0.1f; // emit from the ring only
            _steam = Fx.Loop("OilSteam", transform, new Vector3(0f, -0.02f, 0f), Fx.SteamSettings(3f));
            var sShape = _steam.shape;
            sShape.radius = 0.25f;
        }

        void OnTriggerEnter(Collider other)
        {
            var s = other.GetComponentInParent<Samosa>();
            if (s == null || _inside.Contains(s)) return;
            _inside.Add(s);
            s.InFryer = true;
            _origDrag[s] = s.Body.GetDrag();
            if (!s.IsHeld) s.Body.SetDrag(oilDrag);
            Sfx.PlayAt(Sfx.Hiss, s.transform.position, 0.4f);
            Fx.Burst(s.transform.position, new Fx.Settings
            {
                colorA = new Color(1f, 0.85f, 0.4f, 0.9f), colorB = new Color(1f, 1f, 0.8f, 0.7f),
                sizeMin = 0.015f, sizeMax = 0.035f, speedMin = 0.8f, speedMax = 1.8f, lifeMin = 0.25f, lifeMax = 0.5f,
                gravity = 1.2f, burst = 16, shapeRadius = 0.04f, coneAngle = 50f, additive = true
            }); // oil splash
        }

        void OnTriggerExit(Collider other)
        {
            var s = other.GetComponentInParent<Samosa>();
            if (s == null || !_inside.Remove(s)) return;
            s.InFryer = false;
            if (_origDrag.TryGetValue(s, out float d) && !s.IsHeld) s.Body.SetDrag(d);
            _origDrag.Remove(s);
        }

        void Update()
        {
            _inside.RemoveWhere(s => s == null);

            int frying = 0;
            foreach (var s in _inside)
            {
                if (s.IsHeld) continue; // lifted out with tongs (well, hands)
                s.Cook(Time.deltaTime);
                frying++;
            }

            if (sizzleSource != null)
                sizzleSource.volume = Mathf.MoveTowards(sizzleSource.volume, frying == 0 ? 0.05f : Mathf.Min(0.7f, 0.25f + frying * 0.15f), Time.deltaTime * 2f);

            if (_bubbles != null)
            {
                var em = _bubbles.emission;
                em.rateOverTime = 6f + frying * 28f;
            }
            if (_steam != null)
            {
                var em = _steam.emission;
                em.rateOverTime = 2f + frying * 7f;
            }

            if (glow != null)
                glow.intensity = _baseGlow * (0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 6f, 0f)) + frying * 0.3f;
        }
    }
}
