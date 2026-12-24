using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// First-person grab / place / throw.
    /// The held object stays a dynamic rigidbody and is driven toward a hold point by
    /// velocity, so it still collides with the world (you can knock things over with
    /// what you're holding) instead of clipping through it.
    /// LMB / E : grab, or place what you hold.   Hold RMB : charge throw, release to throw.
    /// Scroll : move the held object nearer or further.
    /// </summary>
    public class PhysicsGrabber : MonoBehaviour
    {
        public Camera cam;
        public FirstPersonController player;
        public float grabRange = 3f;
        public float minHold = 0.7f, maxHold = 2.4f;
        public float followStrength = 18f;
        public float maxFollowSpeed = 12f;
        public float minThrowSpeed = 5f, maxThrowSpeed = 17f;
        public float chargeTime = 0.8f;

        public Grabbable Held { get; private set; }
        public Grabbable Looked { get; private set; }
        public float Charge01 { get; private set; }

        float _holdDist;
        bool _charging;
        float _origDrag, _origAngDrag;
        RigidbodyInterpolation _origInterp;
        Collider[] _heldCols;
        Collider _playerCol;
        int _mask;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            if (player == null) player = GetComponent<FirstPersonController>();
            _playerCol = GetComponent<Collider>();
            _mask = ~(1 << 2); // everything except Ignore Raycast (the player lives there)
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying) { if (Held) Release(Vector3.zero); return; }

            UpdateLookTarget();

            if (GameInput.GrabPressed && Cursor.lockState == CursorLockMode.Locked)
            {
                if (Held) Place();
                else if (Looked) Grab(Looked);
            }

            if (Held)
            {
                float s = GameInput.Scroll;
                if (s != 0f) _holdDist = Mathf.Clamp(_holdDist + s * 0.15f, minHold, maxHold);

                if (GameInput.ThrowHeld)
                {
                    _charging = true;
                    Charge01 = Mathf.Clamp01(Charge01 + Time.deltaTime / chargeTime);
                }
                if (_charging && GameInput.ThrowReleased) Throw();
            }
            else
            {
                Charge01 = 0f;
                _charging = false;
            }
        }

        void UpdateLookTarget()
        {
            Looked = null;
            if (Held) return;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.SphereCast(ray, 0.06f, out var hit, grabRange, _mask, QueryTriggerInteraction.Ignore))
            {
                var g = hit.collider.GetComponentInParent<Grabbable>();
                if (g != null && !g.IsHeld) Looked = g;
            }
        }

        void FixedUpdate()
        {
            if (!Held) return;
            var rb = Held.Body;
            if (rb == null) { Held = null; return; }

            Vector3 target = cam.transform.position + cam.transform.forward * _holdDist;
            Vector3 toTarget = target - rb.worldCenterOfMass;

            // Drop it if it gets wedged far away from the hold point.
            if (toTarget.magnitude > 2.5f) { Release(Vector3.zero); return; }

            Vector3 desired = Vector3.ClampMagnitude(toTarget * followStrength, maxFollowSpeed);
            rb.SetVelocity(Vector3.Lerp(rb.GetVelocity(), desired, 0.6f));

            // Gently keep it upright-ish and facing the same way as the player.
            Quaternion targetRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized + Vector3.forward * 0.0001f);
            Quaternion delta = targetRot * Quaternion.Inverse(rb.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (Mathf.Abs(angle) > 0.01f && !float.IsNaN(axis.x))
                rb.angularVelocity = Vector3.ClampMagnitude(axis * angle * Mathf.Deg2Rad * 8f, 15f);
        }

        void Grab(Grabbable g)
        {
            Held = g;
            g.IsHeld = true;
            var rb = g.Body;
            _origDrag = rb.GetDrag();
            _origAngDrag = rb.GetAngularDrag();
            _origInterp = rb.interpolation;
            rb.useGravity = false;
            rb.SetDrag(8f);
            rb.SetAngularDrag(8f);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.isKinematic = false;

            _holdDist = Mathf.Clamp(g.holdDistance, minHold, maxHold);
            _heldCols = g.GetComponentsInChildren<Collider>();
            if (_playerCol != null)
                foreach (var c in _heldCols) Physics.IgnoreCollision(c, _playerCol, true);

            Sfx.PlayAt(Sfx.Pop, g.transform.position, 0.35f);
        }

        void Place() => Release(player != null ? player.Velocity * 0.5f : Vector3.zero);

        void Throw()
        {
            var g = Held;
            float speed = Mathf.Lerp(minThrowSpeed, maxThrowSpeed, Charge01);
            Vector3 v = cam.transform.forward * speed + (player != null ? player.Velocity : Vector3.zero);
            Release(v);
            g.LastThrownTime = Time.time;
            g.Body.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
            Sfx.PlayAt(Sfx.Whoosh, cam.transform.position + cam.transform.forward, 0.6f);
            CameraShake.Shake(0.08f + 0.12f * Charge01);
            Charge01 = 0f;
            _charging = false;
        }

        void Release(Vector3 velocity)
        {
            if (!Held) return;
            var rb = Held.Body;
            if (rb != null)
            {
                rb.useGravity = true;
                rb.SetDrag(_origDrag);
                rb.SetAngularDrag(_origAngDrag);
                rb.interpolation = _origInterp;
                rb.SetVelocity(velocity);
            }
            if (_playerCol != null && _heldCols != null)
            {
                // Re-enable player collision a moment later so a placed item doesn't pop the player.
                var cols = _heldCols;
                var pc = _playerCol;
                StartCoroutine(ReenableCollision(cols, pc));
            }
            Held.IsHeld = false;
            Held = null;
            _heldCols = null;
        }

        System.Collections.IEnumerator ReenableCollision(Collider[] cols, Collider pc)
        {
            yield return new WaitForSeconds(0.4f);
            foreach (var c in cols) if (c != null && pc != null) Physics.IgnoreCollision(c, pc, false);
        }

        /// <summary>Called when a held item is consumed (e.g. served) so the grabber forgets it.</summary>
        public void ForceDrop(Grabbable g)
        {
            if (Held == g) Release(Vector3.zero);
        }
    }
}
