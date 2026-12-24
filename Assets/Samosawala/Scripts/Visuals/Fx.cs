using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// Holds the particle materials (assigned by the scene builder so they are included in
    /// builds) and creates particle effects from code: one-shot bursts (crumbs, dust, coin
    /// sparkle, smoke puff) and looping emitters (steam, oil bubbles, flame).
    /// </summary>
    public class Fx : MonoBehaviour
    {
        public static Fx Instance { get; private set; }

        [Tooltip("Alpha-blended soft particle material.")]
        public Material alphaMaterial;
        [Tooltip("Additive soft particle material (sparks, flames, glints).")]
        public Material additiveMaterial;

        static Material _fallbackAlpha, _fallbackAdd;

        void Awake() => Instance = this;

        static Material Mat(bool additive)
        {
            if (Instance != null)
            {
                var m = additive ? Instance.additiveMaterial : Instance.alphaMaterial;
                if (m != null) return m;
            }
            // Fallback when the scene has no Fx component (works in the editor).
            if (additive)
            {
                if (_fallbackAdd == null) _fallbackAdd = MakeFallback("Legacy Shaders/Particles/Additive");
                return _fallbackAdd;
            }
            if (_fallbackAlpha == null) _fallbackAlpha = MakeFallback("Legacy Shaders/Particles/Alpha Blended");
            return _fallbackAlpha;
        }

        static Material MakeFallback(string shaderName)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null) sh = Shader.Find("Sprites/Default");
            return new Material(sh) { mainTexture = ProcTex.SoftDot() };
        }

        public struct Settings
        {
            public Color colorA, colorB;
            public float sizeMin, sizeMax;
            public float speedMin, speedMax;
            public float lifeMin, lifeMax;
            public float gravity;
            public float rate;          // particles per second for loops
            public int burst;           // particles for one-shots
            public float shapeRadius;
            public float coneAngle;     // 0 = sphere
            public bool additive;
            public bool fadeOut;
            public bool grow;
            public int maxParticles;
        }

        static ParticleSystem Build(string name, Vector3 pos, Transform parent, Settings s, bool loop)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // cone points up

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = loop ? 1f : 0.2f;
            main.loop = loop;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.lifeMin, s.lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.speedMin, s.speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(s.sizeMin, s.sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(s.colorA, s.colorB);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = s.gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = s.maxParticles > 0 ? s.maxParticles : 200;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = loop ? s.rate : 0f;
            if (!loop) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, s.burst)) });

            var shape = ps.shape;
            shape.enabled = true;
            if (s.coneAngle > 0f)
            {
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = s.coneAngle;
            }
            else shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(0.001f, s.shapeRadius);

            if (s.fadeOut)
            {
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
            }

            if (s.grow)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat(s.additive);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = s.additive ? -1f : 0f;
            return ps;
        }

        /// <summary>One-shot burst that destroys itself.</summary>
        public static void Burst(Vector3 pos, Settings s)
        {
            var ps = Build("FxBurst", pos, null, s, false);
            ps.Play();
            Destroy(ps.gameObject, s.lifeMax + 0.5f);
        }

        /// <summary>Looping emitter attached to a parent. Starts playing.</summary>
        public static ParticleSystem Loop(string name, Transform parent, Vector3 localPos, Settings s)
        {
            var ps = Build(name, parent != null ? parent.TransformPoint(localPos) : localPos, parent, s, true);
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ presets

        public static void Crumbs(Vector3 pos, Color c) => Burst(pos, new Settings
        {
            colorA = c, colorB = c * 0.7f, sizeMin = 0.015f, sizeMax = 0.035f, speedMin = 1f, speedMax = 2.6f,
            lifeMin = 0.4f, lifeMax = 0.8f, gravity = 1.5f, burst = 14, shapeRadius = 0.03f, coneAngle = 55f
        });

        public static void Dust(Vector3 pos, float scale = 1f) => Burst(pos, new Settings
        {
            colorA = new Color(0.75f, 0.68f, 0.55f, 0.55f), colorB = new Color(0.6f, 0.55f, 0.45f, 0.35f),
            sizeMin = 0.12f * scale, sizeMax = 0.3f * scale, speedMin = 0.3f, speedMax = 1.2f * scale,
            lifeMin = 0.5f, lifeMax = 1.0f, gravity = -0.05f, burst = Mathf.RoundToInt(10 * scale), shapeRadius = 0.08f, coneAngle = 75f,
            fadeOut = true, grow = true
        });

        public static void Sparkle(Vector3 pos, Color c) => Burst(pos, new Settings
        {
            colorA = c, colorB = Color.white, sizeMin = 0.04f, sizeMax = 0.09f, speedMin = 1.2f, speedMax = 3f,
            lifeMin = 0.35f, lifeMax = 0.7f, gravity = 0.6f, burst = 22, shapeRadius = 0.05f, additive = true, fadeOut = true
        });

        public static void SmokePuff(Vector3 pos) => Burst(pos, new Settings
        {
            colorA = new Color(0.15f, 0.13f, 0.12f, 0.7f), colorB = new Color(0.3f, 0.28f, 0.26f, 0.5f),
            sizeMin = 0.15f, sizeMax = 0.35f, speedMin = 0.4f, speedMax = 1f, lifeMin = 1f, lifeMax = 1.8f,
            gravity = -0.08f, burst = 12, shapeRadius = 0.05f, coneAngle = 20f, fadeOut = true, grow = true
        });

        public static Settings SteamSettings(float rate) => new Settings
        {
            colorA = new Color(1f, 1f, 1f, 0.35f), colorB = new Color(0.9f, 0.9f, 0.9f, 0.18f),
            sizeMin = 0.08f, sizeMax = 0.2f, speedMin = 0.25f, speedMax = 0.6f, lifeMin = 1.2f, lifeMax = 2f,
            gravity = -0.03f, rate = rate, shapeRadius = 0.05f, coneAngle = 12f, fadeOut = true, grow = true, maxParticles = 120
        };

        public static Settings BurntSmokeSettings() => new Settings
        {
            colorA = new Color(0.12f, 0.1f, 0.09f, 0.6f), colorB = new Color(0.25f, 0.23f, 0.22f, 0.4f),
            sizeMin = 0.08f, sizeMax = 0.18f, speedMin = 0.3f, speedMax = 0.7f, lifeMin = 1.2f, lifeMax = 2.2f,
            gravity = -0.04f, rate = 10f, shapeRadius = 0.03f, coneAngle = 10f, fadeOut = true, grow = true, maxParticles = 60
        };
    }
}
