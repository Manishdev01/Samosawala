using System.Collections.Generic;
using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// The serving spot on the counter. Put a samosa here (placed or tossed) and the
    /// customer at the front of the queue takes it.
    /// Golden = cash (more if perfect). Raw, burnt or dirty = angry customer and Chaos.
    /// Customers can order more than one samosa; they wait until the order is complete.
    /// Samosas are tracked with Enter/Exit (not OnTriggerStay) because resting
    /// rigidbodies fall asleep and stop sending Stay events.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ServeZone : MonoBehaviour
    {
        public CustomerQueue queue;
        public PhysicsGrabber grabber;

        readonly HashSet<Samosa> _inside = new HashSet<Samosa>();

        void Start() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            var s = other.GetComponentInParent<Samosa>();
            if (s != null) _inside.Add(s);
        }

        void OnTriggerExit(Collider other)
        {
            var s = other.GetComponentInParent<Samosa>();
            if (s != null) _inside.Remove(s);
        }

        void Update()
        {
            _inside.RemoveWhere(s => s == null);
            if (queue == null || _inside.Count == 0) return;

            var customer = queue.FrontCustomerReady;
            if (customer == null) return; // nobody waiting at the counter yet

            Samosa pick = null;
            foreach (var s in _inside)
                if (!s.IsHeld) { pick = s; break; }
            if (pick == null) return;

            _inside.Remove(pick);
            Vector3 at = pick.transform.position;
            if (grabber != null) grabber.ForceDrop(pick);

            if (pick.Dirty)
            {
                customer.MakeAngry("Dirty samosa?! Chhee!", GameManager.ChaosKind.BadOrder, 10f);
            }
            else if (pick.State == Samosa.CookState.Golden)
            {
                GameManager.Instance?.SellSamosa(at, pick.IsPerfect, customer.IsVip);
                customer.ReceiveSamosa();
                if (customer.Remaining <= 0)
                {
                    GameManager.Instance?.CompleteOrder(customer.HeadPosition, customer.Patience01);
                    customer.Serve();
                }
                else
                {
                    GameManager.Instance?.Popup(customer.HeadPosition, customer.Remaining + " more, bhaiya!", Color.white);
                }
            }
            else
            {
                string label = pick.State == Samosa.CookState.Raw ? "Raw samosa?!" : "Burnt samosa?!";
                customer.MakeAngry(label, GameManager.ChaosKind.BadOrder, 10f);
            }
            Destroy(pick.gameObject);
        }
    }
}
