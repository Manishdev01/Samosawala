using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Samosawala
{
    /// <summary>
    /// A customer driven by a NavMeshAgent with a small state machine:
    /// Walking -> Waiting (patience drains) -> Happy (served) or Angry (timeout / hit / bad food) -> Leaving.
    /// Each customer orders 1-3 samosas; VIPs (gold turban) pay double but are impatient.
    /// Built from primitives with swinging arms and legs, a face that frowns as patience
    /// runs out, and a random outfit so the queue doesn't look like clones.
    /// A kinematic rigidbody lets thrown objects register hits on them.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class CustomerNPC : MonoBehaviour
    {
        public enum Mood { Walking, Waiting, Happy, Angry }

        public Mood State { get; private set; } = Mood.Walking;
        public float Patience01 => maxPatience <= 0f ? 0f : Mathf.Clamp01(_patience / maxPatience);
        public bool AtSlot { get; private set; }
        public Vector3 HeadPosition => transform.position + Vector3.up * 2.05f;

        public int OrderSize { get; private set; } = 1;
        public int Remaining { get; private set; } = 1;
        public bool IsVip { get; private set; }

        public float maxPatience = 22f;
        public float walkSpeed = 1.8f;
        public float fleeSpeed = 6.5f;
        public float hitSpeedThreshold = 2.5f;

        static readonly Color[] Shirts =
        {
            new Color(0.2f, 0.45f, 0.85f), new Color(0.85f, 0.3f, 0.3f), new Color(0.25f, 0.65f, 0.4f),
            new Color(0.95f, 0.75f, 0.2f), new Color(0.6f, 0.35f, 0.75f), new Color(0.95f, 0.95f, 0.92f),
            new Color(0.95f, 0.5f, 0.2f), new Color(0.2f, 0.7f, 0.75f)
        };
        static readonly Color[] Pants =
        {
            new Color(0.2f, 0.22f, 0.3f), new Color(0.45f, 0.35f, 0.25f), new Color(0.15f, 0.15f, 0.15f),
            new Color(0.85f, 0.82f, 0.75f), new Color(0.3f, 0.35f, 0.45f)
        };
        static readonly Color[] Skins =
        {
            new Color(0.55f, 0.38f, 0.26f), new Color(0.7f, 0.5f, 0.35f), new Color(0.8f, 0.6f, 0.45f), new Color(0.45f, 0.3f, 0.2f)
        };
        static readonly Color[] Hair = { new Color(0.08f, 0.06f, 0.05f), new Color(0.2f, 0.13f, 0.08f), new Color(0.55f, 0.55f, 0.55f) };
        static readonly Color AngryShirt = new Color(0.9f, 0.15f, 0.1f);

        NavMeshAgent _agent;
        CustomerQueue _queue;
        Vector3 _exitPos;
        float _patience;
        Transform _visual, _head, _legL, _legR, _armL, _armR, _browL, _browR, _mouth;
        Material _shirtMat;
        Color _shirtColor;
        readonly List<Material> _mats = new List<Material>();
        Material _base;
        float _walkPhase;
        float _hop;

        public void Init(CustomerQueue queue, Material bodyMaterial, Vector3 exitPos, bool vip, int orderSize, float patienceScale)
        {
            _queue = queue;
            _exitPos = exitPos;
            _base = bodyMaterial;
            IsVip = vip;
            OrderSize = Remaining = Mathf.Max(1, orderSize);

            _agent = GetComponent<NavMeshAgent>();
            _agent.speed = walkSpeed * Random.Range(0.9f, 1.15f);
            _agent.acceleration = 10f;
            _agent.angularSpeed = 540f;
            _agent.stoppingDistance = 0.05f;
            _agent.radius = 0.32f;
            _agent.height = 1.8f;
            _agent.autoBraking = true;

            // Bigger orders get a little more patience; VIPs are impatient.
            maxPatience = (maxPatience + Random.Range(-3f, 4f) + (OrderSize - 1) * 6f) * patienceScale * (vip ? 0.75f : 1f);
            _patience = maxPatience;
            BuildVisual();
        }

        // ------------------------------------------------------------------ looks

        Material NewMat(Color c, float smooth = 0.25f)
        {
            Material m = _base != null ? new Material(_base) : new Material(Shader.Find("Standard"));
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            _mats.Add(m);
            return m;
        }

        Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default(Vector3))
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>Empty pivot (so limbs swing from the hip / shoulder, not their centre).</summary>
        Transform Pivot(Transform parent, Vector3 pos)
        {
            var t = new GameObject("Pivot").transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        void BuildVisual()
        {
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            float scale = Random.Range(0.92f, 1.06f);
            _visual.localScale = Vector3.one * scale;

            _shirtColor = IsVip ? new Color(0.98f, 0.97f, 0.92f) : Shirts[Random.Range(0, Shirts.Length)];
            _shirtMat = NewMat(_shirtColor);
            var pants = NewMat(Pants[Random.Range(0, Pants.Length)]);
            var skin = NewMat(Skins[Random.Range(0, Skins.Length)], 0.35f);
            var dark = NewMat(new Color(0.05f, 0.05f, 0.05f), 0.6f);
            var shoes = NewMat(new Color(0.18f, 0.12f, 0.08f));

            // Legs (pivot at hip)
            _legL = Pivot(_visual, new Vector3(-0.11f, 0.85f, 0f));
            _legR = Pivot(_visual, new Vector3(0.11f, 0.85f, 0f));
            foreach (var leg in new[] { _legL, _legR })
            {
                Part(PrimitiveType.Capsule, leg, new Vector3(0f, -0.42f, 0f), new Vector3(0.17f, 0.42f, 0.17f), pants);
                Part(PrimitiveType.Cube, leg, new Vector3(0f, -0.83f, 0.05f), new Vector3(0.15f, 0.08f, 0.26f), shoes);
            }

            // Torso + belly
            Part(PrimitiveType.Capsule, _visual, new Vector3(0f, 1.22f, 0f), new Vector3(0.5f, 0.42f, 0.34f), _shirtMat);
            if (IsVip)
            {
                // Gold sash for the VIP
                Part(PrimitiveType.Cube, _visual, new Vector3(0f, 1.25f, 0f), new Vector3(0.52f, 0.08f, 0.36f), NewMat(new Color(1f, 0.78f, 0.15f), 0.8f), new Vector3(0f, 0f, 35f));
            }

            // Arms (pivot at shoulder)
            _armL = Pivot(_visual, new Vector3(-0.3f, 1.5f, 0f));
            _armR = Pivot(_visual, new Vector3(0.3f, 1.5f, 0f));
            foreach (var arm in new[] { _armL, _armR })
            {
                Part(PrimitiveType.Capsule, arm, new Vector3(0f, -0.26f, 0f), new Vector3(0.13f, 0.27f, 0.13f), _shirtMat);
                Part(PrimitiveType.Sphere, arm, new Vector3(0f, -0.55f, 0f), Vector3.one * 0.12f, skin);
            }

            // Head
            Part(PrimitiveType.Cylinder, _visual, new Vector3(0f, 1.66f, 0f), new Vector3(0.14f, 0.05f, 0.14f), skin); // neck
            _head = Pivot(_visual, new Vector3(0f, 1.84f, 0f));
            Part(PrimitiveType.Sphere, _head, Vector3.zero, new Vector3(0.38f, 0.42f, 0.38f), skin);
            Part(PrimitiveType.Sphere, _head, new Vector3(0f, 0f, 0.19f), new Vector3(0.07f, 0.09f, 0.07f), skin); // nose

            if (IsVip)
            {
                // Turban + jewel
                var gold = NewMat(new Color(1f, 0.72f, 0.1f), 0.7f);
                Part(PrimitiveType.Sphere, _head, new Vector3(0f, 0.15f, -0.01f), new Vector3(0.44f, 0.26f, 0.44f), gold);
                Part(PrimitiveType.Sphere, _head, new Vector3(0f, 0.17f, 0.2f), Vector3.one * 0.06f, NewMat(new Color(0.9f, 0.1f, 0.2f), 0.9f));
            }
            else
            {
                var hair = NewMat(Hair[Random.Range(0, Hair.Length)], 0.4f);
                Part(PrimitiveType.Sphere, _head, new Vector3(0f, 0.08f, -0.03f), new Vector3(0.4f, 0.3f, 0.4f), hair);
                if (Random.value < 0.35f) // cap
                {
                    var cap = NewMat(Shirts[Random.Range(0, Shirts.Length)]);
                    Part(PrimitiveType.Cylinder, _head, new Vector3(0f, 0.17f, 0f), new Vector3(0.4f, 0.05f, 0.4f), cap);
                    Part(PrimitiveType.Cube, _head, new Vector3(0f, 0.15f, 0.2f), new Vector3(0.28f, 0.02f, 0.16f), cap);
                }
                if (Random.value < 0.4f) // moustache
                    Part(PrimitiveType.Cube, _head, new Vector3(0f, -0.06f, 0.18f), new Vector3(0.14f, 0.025f, 0.03f), hair);
            }

            // Face: eyes, brows (tilt with mood), mouth
            for (int i = -1; i <= 1; i += 2)
            {
                Part(PrimitiveType.Sphere, _head, new Vector3(0.075f * i, 0.04f, 0.17f), new Vector3(0.07f, 0.07f, 0.03f), NewMat(Color.white, 0.6f));
                Part(PrimitiveType.Sphere, _head, new Vector3(0.075f * i, 0.04f, 0.185f), new Vector3(0.035f, 0.035f, 0.02f), dark);
            }
            _browL = Part(PrimitiveType.Cube, _head, new Vector3(-0.075f, 0.1f, 0.18f), new Vector3(0.08f, 0.015f, 0.02f), dark);
            _browR = Part(PrimitiveType.Cube, _head, new Vector3(0.075f, 0.1f, 0.18f), new Vector3(0.08f, 0.015f, 0.02f), dark);
            _mouth = Part(PrimitiveType.Cube, _head, new Vector3(0f, -0.1f, 0.17f), new Vector3(0.09f, 0.018f, 0.02f), dark);
        }

        // ------------------------------------------------------------------ behaviour

        public void GoToSlot(Vector3 pos)
        {
            if (State == Mood.Happy || State == Mood.Angry) return;
            AtSlot = false;
            if (State == Mood.Waiting) State = Mood.Walking;
            _agent.SetDestination(pos);
        }

        void Update()
        {
            if (_agent == null || !_agent.isOnNavMesh) return;

            switch (State)
            {
                case Mood.Walking:
                    if (ReachedDestination())
                    {
                        AtSlot = true;
                        State = Mood.Waiting;
                    }
                    break;

                case Mood.Waiting:
                    FaceCounter();
                    if (GameManager.Instance == null || GameManager.Instance.IsPlaying)
                        _patience -= Time.deltaTime;
                    if (_patience <= 0f) MakeAngry("Too slow!", GameManager.ChaosKind.AngryCustomer, 12f);
                    break;

                case Mood.Happy:
                case Mood.Angry:
                    if (ReachedDestination()) { _queue?.NotifyGone(this); Destroy(gameObject); }
                    break;
            }

            Animate();
        }

        void Animate()
        {
            float speed = _agent.velocity.magnitude;
            bool moving = speed > 0.1f;
            _walkPhase += Time.deltaTime * (moving ? 4f + speed * 2.5f : 0f);
            float swing = moving ? Mathf.Sin(_walkPhase) * Mathf.Clamp(speed * 18f, 0f, 40f) : 0f;

            _legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            _legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);

            float armL = -swing * 0.8f, armR = swing * 0.8f;
            float armSide = 6f;
            if (State == Mood.Angry && !moving) { armL = -150f + Mathf.Sin(Time.time * 18f) * 20f; armR = -150f - Mathf.Sin(Time.time * 18f) * 20f; }
            else if (State == Mood.Angry) { armL = -160f; armR = -160f; armSide = 20f; } // hands up, running away
            else if (State == Mood.Happy && _hop > 0f) { armL = armR = -170f; }
            else if (State == Mood.Waiting && Patience01 < 0.35f) { armL = -20f; armR = -20f; armSide = 40f; } // hands on hips
            _armL.localRotation = Quaternion.Euler(armL, 0f, -armSide); // tilt outward from the body
            _armR.localRotation = Quaternion.Euler(armR, 0f, armSide);

            // Body bob, happy hop and angry shake.
            float bob = moving ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.05f : 0f;
            float breathe = Mathf.Sin(Time.time * 2f) * 0.008f;
            float hopY = 0f;
            if (_hop > 0f)
            {
                _hop -= Time.deltaTime;
                hopY = Mathf.Abs(Mathf.Sin(_hop * 9f)) * 0.25f;
            }
            float shake = State == Mood.Angry ? Mathf.Sin(Time.time * 60f) * 4f : 0f;
            if (State == Mood.Waiting && Patience01 < 0.25f) shake = Mathf.Sin(Time.time * 30f) * 2f; // tapping, fuming
            _visual.localPosition = new Vector3(0f, bob + breathe + hopY, 0f);
            _visual.localRotation = Quaternion.Euler(0f, 0f, shake);

            // Face: brows tilt in and mouth flattens as patience drops.
            float anger = State == Mood.Angry ? 1f : State == Mood.Happy ? -0.6f : 1f - Patience01;
            _browL.localRotation = Quaternion.Euler(0f, 0f, -anger * 25f);
            _browR.localRotation = Quaternion.Euler(0f, 0f, anger * 25f);
            _mouth.localScale = new Vector3(0.09f - Mathf.Max(0f, anger) * 0.03f, State == Mood.Happy ? 0.04f : 0.018f, 0.02f);

            // Shirt flushes red when the customer is angry.
            Color target = State == Mood.Angry ? Color.Lerp(_shirtColor, AngryShirt, 0.6f) : _shirtColor;
            _shirtMat.color = Color.Lerp(_shirtMat.color, target, Time.deltaTime * 6f);

            // Head turns to look at the player while waiting.
            if (State == Mood.Waiting && Camera.main != null)
            {
                Vector3 to = Camera.main.transform.position - _head.position;
                Vector3 local = transform.InverseTransformDirection(to);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -50f, 50f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -20f, 20f);
                _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(pitch, yaw, 0f), Time.deltaTime * 4f);
            }
            else _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.identity, Time.deltaTime * 4f);
        }

        bool ReachedDestination() =>
            !_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance + 0.1f;

        void FaceCounter()
        {
            Vector3 dir = Vector3.back; // the counter is toward -Z of the queue
            Quaternion look = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * 6f);
        }

        /// <summary>One samosa of the order handed over. Refills a bit of patience.</summary>
        public void ReceiveSamosa()
        {
            Remaining = Mathf.Max(0, Remaining - 1);
            _patience = Mathf.Min(maxPatience, _patience + maxPatience * 0.2f);
            _hop = 0.35f;
        }

        public void Serve()
        {
            if (State == Mood.Happy || State == Mood.Angry) return;
            State = Mood.Happy;
            _hop = 0.7f;
            _queue?.NotifyLeaving(this);
            _agent.speed = walkSpeed * 1.2f;
            _agent.SetDestination(_exitPos);
            Sfx.PlayAt(Sfx.Cheer, HeadPosition, 0.7f);
            string[] lines = { "Mast samosa!", "Ekdum garam!", "Wah bhai!", "Kya baat hai!" };
            GameManager.Instance?.Popup(HeadPosition, lines[Random.Range(0, lines.Length)], new Color(0.4f, 1f, 0.5f));
        }

        public void MakeAngry(string reason, GameManager.ChaosKind kind, float chaos)
        {
            if (State == Mood.Angry) return;
            bool wasHappy = State == Mood.Happy;
            State = Mood.Angry;
            if (!wasHappy) _queue?.NotifyLeaving(this);
            _agent.speed = fleeSpeed;
            _agent.acceleration = 30f;
            _agent.SetDestination(_exitPos);
            Sfx.PlayAt(Sfx.Angry, HeadPosition, 0.9f);
            GameManager.Instance?.AddChaos(chaos, reason, HeadPosition, kind);
        }

        void OnCollisionEnter(Collision c)
        {
            var g = c.collider.GetComponentInParent<Grabbable>();
            if (g == null || g.IsHeld) return;
            if (c.relativeVelocity.magnitude < hitSpeedThreshold) return;

            Vector3 p = c.GetContact(0).point;
            Sfx.PlayAt(Sfx.Thud, p, 1f);
            Fx.Dust(p, 0.5f);
            if (State == Mood.Angry) return; // already running away
            MakeAngry("Hit a customer!", GameManager.ChaosKind.NpcHit, 15f);
        }

        void OnDestroy()
        {
            foreach (var m in _mats) if (m != null) Destroy(m);
        }
    }
}
