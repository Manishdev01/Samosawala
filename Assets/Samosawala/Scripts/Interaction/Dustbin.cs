using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// The kachra dabba. Drop or toss a dirty, burnt or raw-and-dropped samosa in here to
    /// clean up: it disappears and Chaos goes down. Binning a good golden samosa is just waste.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Dustbin : MonoBehaviour
    {
        public float chaosRelief = 4f;

        void Start() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerStay(Collider other) // Stay, so a samosa released inside the bin still counts
        {
            var s = other.GetComponentInParent<Samosa>();
            if (s == null || s.IsHeld) return;

            Vector3 at = transform.position + Vector3.up * 0.6f;
            var gm = GameManager.Instance;
            if (s.Dirty || s.State == Samosa.CookState.Burnt)
                gm?.ReduceChaos(chaosRelief, s.Dirty ? "Cleaned up!" : "Burnt one binned", at);
            else
                gm?.Popup(at, "Wasted a good samosa...", new Color(1f, 0.8f, 0.5f));

            Sfx.PlayAt(Sfx.Trash, at, 0.9f);
            Fx.Dust(transform.position + Vector3.up * 0.45f, 0.6f);
            Destroy(s.gameObject);
        }
    }
}
