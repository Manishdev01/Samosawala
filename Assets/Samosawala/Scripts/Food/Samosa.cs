using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// A samosa that cooks while it sits in the fryer: Raw -> Golden -> Burnt.
    /// The first few seconds of Golden are the PERFECT window: pull it out then for a bonus
    /// (it glows while in the window). Colour blends continuously with cook progress,
    /// golden samosas steam, burnt ones smoke, and a samosa that hits the floor is dirty.
    /// </summary>
    public class Samosa : Grabbable
    {
        public enum CookState { Raw, Golden, Burnt }

        [Header("Cooking")]
        public float secondsToGolden = 6f;
        public float secondsToBurnt = 13f;
        [Tooltip("Seconds after turning golden during which the samosa counts as perfect.")]
        public float perfectWindow = 2.5f;

        public static readonly Color RawColor = new Color(0.96f, 0.9f, 0.7f);
        public static readonly Color GoldenColor = new Color(0.9f, 0.56f, 0.16f);
        public static readonly Color BurntColor = new Color(0.14f, 0.09f, 0.05f);

        public CookState State { get; private set; } = CookState.Raw;
        public float CookTime { get; private set; }
        public bool InFryer { get; set; }
        /// <summary>Touched the floor: customers won't accept it. Bin it to clean up.</summary>
        public bool Dirty { get; private set; }

        public bool IsPerfect => State == CookState.Golden && CookTime < secondsToGolden + perfectWindow;
        public float Progress01 => Mathf.Clamp01(CookTime / secondsToBurnt);

        Renderer _renderer;
        Material _mat;
        ParticleSystem _steam, _smoke;
        float _lastCookTime = -999f;

        void Start()
        {
            _renderer = GetComponentInChildren<Renderer>();
            if (_renderer != null)
            {
                _mat = _renderer.material; // per-samosa instance
                _mat.color = RawColor;
                _mat.EnableKeyword("_EMISSION");
                if (_mat.HasProperty("_EmissionColor")) _mat.SetColor("_EmissionColor", Color.black);
            }
            displayName = "Samosa";
        }

        public void Cook(float dt)
        {
            _lastCookTime = Time.time;
            if (State == CookState.Burnt) return;
            CookTime += dt;

            if (State == CookState.Raw && CookTime >= secondsToGolden)
            {
                State = CookState.Golden;
                Sfx.PlayAt(Sfx.Pop, transform.position, 0.8f);
                GameManager.Instance?.Popup(transform.position, "Golden! Pull it out now", new Color(1f, 0.8f, 0.2f));
                Fx.Sparkle(transform.position + Vector3.up * 0.05f, new Color(1f, 0.75f, 0.2f));
            }
            else if (State == CookState.Golden && CookTime >= secondsToBurnt)
            {
                State = CookState.Burnt;
                Sfx.PlayAt(Sfx.Hiss, transform.position, 0.9f);
                Fx.SmokePuff(transform.position);
                GameManager.Instance?.AddChaos(6f, "Burnt samosa!", transform.position, GameManager.ChaosKind.Burnt);
            }
            UpdateColor();
        }

        void Update()
        {
            UpdateEmission();
            UpdateParticles();
        }

        void UpdateColor()
        {
            if (_mat == null) return;
            Color c = CookTime < secondsToGolden
                ? Color.Lerp(RawColor, GoldenColor, CookTime / secondsToGolden)
                : Color.Lerp(GoldenColor, BurntColor, (CookTime - secondsToGolden) / (secondsToBurnt - secondsToGolden));
            if (Dirty) c = Color.Lerp(c, new Color(0.35f, 0.3f, 0.25f), 0.45f);
            _mat.color = c;
        }

        void UpdateEmission()
        {
            if (_mat == null || !_mat.HasProperty("_EmissionColor")) return;
            Color e = Color.black;
            // Pulse while frying inside the perfect window: "take me out now!"
            if (InFryer && !IsHeld && IsPerfect)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                e = new Color(1f, 0.55f, 0.1f) * (0.25f + 0.45f * pulse);
            }
            else if (State == CookState.Golden && Time.time - _lastCookTime < 3f)
                e = new Color(0.6f, 0.3f, 0.05f) * 0.15f; // fresh from the oil: warm sheen
            _mat.SetColor("_EmissionColor", e);
        }

        void UpdateParticles()
        {
            float sinceFryer = Time.time - _lastCookTime;
            if (State == CookState.Golden && !Dirty)
            {
                if (_steam == null)
                    _steam = Fx.Loop("Steam", transform, Vector3.up * 0.06f, Fx.SteamSettings(8f));
                var em = _steam.emission;
                em.rateOverTime = Mathf.Lerp(8f, 1.5f, Mathf.Clamp01(sinceFryer / 10f));
                _steam.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // always rise straight up
            }
            else if (_steam != null)
            {
                Destroy(_steam.gameObject);
                _steam = null;
            }

            if (State == CookState.Burnt)
            {
                if (_smoke == null) _smoke = Fx.Loop("Smoke", transform, Vector3.up * 0.06f, Fx.BurntSmokeSettings());
                _smoke.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            }
        }

        void OnCollisionEnter(Collision c)
        {
            if (Dirty || IsHeld) return;
            if (c.collider.GetComponentInParent<Floor>() == null) return;
            Dirty = true;
            Fx.Crumbs(transform.position, _mat != null ? _mat.color : RawColor);
            UpdateColor();
        }

        public override string Describe()
        {
            string s;
            switch (State)
            {
                case CookState.Raw: s = "Raw samosa"; break;
                case CookState.Golden: s = IsPerfect ? "Perfect golden samosa" : "Golden samosa"; break;
                default: s = "Burnt samosa"; break;
            }
            return Dirty ? "Dirty " + s.ToLowerInvariant() + " (bin it!)" : s;
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }

        /// <summary>Builds a samosa GameObject at runtime: a puffy triangular pastry.</summary>
        public static Samosa Create(Vector3 position, Material baseMaterial)
        {
            var go = new GameObject("Samosa");
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            go.AddComponent<MeshFilter>().sharedMesh = BuildVisualMesh();
            var mr = go.AddComponent<MeshRenderer>();
            if (baseMaterial != null) mr.sharedMaterial = baseMaterial;

            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = BuildColliderMesh();
            col.convex = true;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.15f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var s = go.AddComponent<Samosa>();
            s.holdDistance = 1.0f;

            var impact = go.AddComponent<ImpactChaos>();
            impact.chaosAmount = 3f;
            impact.messLabel = "Samosa on the floor!";
            impact.minImpactSpeed = 1.5f;
            return s;
        }

        // ------------------------------------------------------------------ meshes

        const float R = 0.11f;   // base triangle radius
        const float H = 0.13f;   // height

        static void Corners(out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 top, out Vector3 off)
        {
            a = new Vector3(0f, 0f, R);
            b = new Vector3(R * Mathf.Sin(2.094f), 0f, R * Mathf.Cos(2.094f));
            c = new Vector3(-R * Mathf.Sin(2.094f), 0f, R * Mathf.Cos(2.094f));
            top = new Vector3(0f, H, 0f);
            off = new Vector3(0f, -H * 0.35f, 0f); // pivot near the centre of mass
        }

        static Vector3[][] OutwardFaces(Vector3 a, Vector3 b, Vector3 c, Vector3 top)
        {
            Vector3[][] faces =
            {
                new[] { a, c, b },      // bottom
                new[] { a, b, top },
                new[] { b, c, top },
                new[] { c, a, top },
            };
            // Make every face wind outward (Unity: normal = cross(p1 - p0, p2 - p0) is the front side).
            Vector3 centroid = (a + b + c + top) * 0.25f;
            for (int f = 0; f < 4; f++)
            {
                var p = faces[f];
                Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
                Vector3 faceCenter = (p[0] + p[1] + p[2]) / 3f;
                if (Vector3.Dot(n, faceCenter - centroid) < 0f) { var t = p[1]; p[1] = p[2]; p[2] = t; }
            }
            return faces;
        }

        static Mesh _colliderMesh, _visualMesh;

        /// <summary>Simple 4-face tetrahedron: cheap and stable as a convex collider.</summary>
        static Mesh BuildColliderMesh()
        {
            if (_colliderMesh != null) return _colliderMesh;
            Corners(out var a, out var b, out var c, out var top, out var off);
            var faces = OutwardFaces(a, b, c, top);
            var verts = new Vector3[12];
            var tris = new int[12];
            for (int f = 0; f < 4; f++)
                for (int v = 0; v < 3; v++)
                {
                    verts[f * 3 + v] = faces[f][v] + off;
                    tris[f * 3 + v] = f * 3 + v;
                }
            var m = new Mesh { name = "SamosaCollider", vertices = verts, triangles = tris };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _colliderMesh = m;
            return m;
        }

        /// <summary>
        /// Visual mesh: every face is subdivided and puffed outward (0 at the edges, most in
        /// the middle) so it reads as a stuffed pastry, with a slightly wavy crimp along the
        /// edges. Faces keep separate vertices so the folded edges stay crisp.
        /// </summary>
        static Mesh BuildVisualMesh()
        {
            if (_visualMesh != null) return _visualMesh;
            Corners(out var a, out var b, out var c, out var top, out var off);
            var faces = OutwardFaces(a, b, c, top);

            const int N = 7;
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            for (int f = 0; f < 4; f++)
            {
                Vector3 p0 = faces[f][0], p1 = faces[f][1], p2 = faces[f][2];
                Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                bool bottom = f == 0;
                var index = new int[N + 1, N + 1];

                for (int i = 0; i <= N; i++)
                    for (int j = 0; j <= N - i; j++)
                    {
                        float w1 = i / (float)N, w2 = j / (float)N, w0 = 1f - w1 - w2;
                        Vector3 p = p0 * w0 + p1 * w1 + p2 * w2;
                        float edge = Mathf.Min(w0, Mathf.Min(w1, w2)) * 3f; // 0 at edges, 1 at centre
                        float puff = Mathf.Pow(Mathf.Clamp01(edge), 0.55f) * (bottom ? 0f : 0.02f);
                        // Crimp: tiny wave along the edges where the dough is folded.
                        float crimp = edge < 0.12f ? Mathf.Sin((w0 * 3f + w1 * 7f + w2 * 11f) * 18f) * 0.003f : 0f;
                        p += normal * (puff + crimp);
                        index[i, j] = verts.Count;
                        verts.Add(p + off);
                        uvs.Add(new Vector2(w1 + w2 * 0.5f, w2 * 0.866f) * 1.5f + new Vector2(f * 0.37f, f * 0.21f));
                    }

                for (int i = 0; i < N; i++)
                    for (int j = 0; j < N - i; j++)
                    {
                        tris.Add(index[i, j]); tris.Add(index[i + 1, j]); tris.Add(index[i, j + 1]);
                        if (j < N - i - 1)
                        {
                            tris.Add(index[i + 1, j]); tris.Add(index[i + 1, j + 1]); tris.Add(index[i, j + 1]);
                        }
                    }
            }

            var m = new Mesh { name = "SamosaMesh" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            _visualMesh = m;
            return m;
        }
    }
}
