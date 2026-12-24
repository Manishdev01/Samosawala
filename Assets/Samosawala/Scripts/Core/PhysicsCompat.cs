using UnityEngine;

namespace Samosawala
{
    /// <summary>Rigidbody property names changed in Unity 6 (velocity -> linearVelocity, drag -> linearDamping).</summary>
    public static class PhysicsCompat
    {
        public static Vector3 GetVelocity(this Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        public static void SetVelocity(this Rigidbody rb, Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }

        public static float GetDrag(this Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearDamping;
#else
            return rb.drag;
#endif
        }

        public static void SetDrag(this Rigidbody rb, float d)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = d;
#else
            rb.drag = d;
#endif
        }

        public static float GetAngularDrag(this Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.angularDamping;
#else
            return rb.angularDrag;
#endif
        }

        public static void SetAngularDrag(this Rigidbody rb, float d)
        {
#if UNITY_6000_0_OR_NEWER
            rb.angularDamping = d;
#else
            rb.angularDrag = d;
#endif
        }
    }
}
