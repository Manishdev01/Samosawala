using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// Simple first-person controller (CharacterController based) that can also
    /// shove loose props it walks into, so stools and bottles can be knocked over.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        public Transform cameraPivot;
        public float walkSpeed = 3.2f;
        public float sprintSpeed = 5.2f;
        public float lookSensitivity = 1.0f;
        public float jumpHeight = 0.9f;
        public float gravity = -20f;
        [Tooltip("How hard the player shoves rigidbodies they walk into.")]
        public float pushPower = 2.5f;

        CharacterController _cc;
        float _pitch;
        float _yVel;
        Vector3 _planarVel;

        public Vector3 Velocity => _planarVel + Vector3.up * _yVel;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (cameraPivot == null && Camera.main != null) cameraPivot = Camera.main.transform;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool canAct = gm == null || gm.IsPlaying;

            if (canAct && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = GameInput.Look * lookSensitivity;
                transform.Rotate(0f, look.x, 0f);
                _pitch = Mathf.Clamp(_pitch - look.y, -85f, 85f);
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }

            if (GameInput.EscapePressed)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (canAct && Cursor.lockState != CursorLockMode.Locked && GameInput.AnyClick)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Vector2 move = canAct ? GameInput.Move : Vector2.zero;
            float speed = GameInput.Sprint ? sprintSpeed : walkSpeed;
            Vector3 target = (transform.right * move.x + transform.forward * move.y) * speed;
            _planarVel = Vector3.MoveTowards(_planarVel, target, 30f * Time.deltaTime);

            if (_cc.isGrounded)
            {
                _yVel = -2f;
                if (canAct && GameInput.JumpPressed) _yVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            _yVel += gravity * Time.deltaTime;

            _cc.Move((_planarVel + Vector3.up * _yVel) * Time.deltaTime);
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var rb = hit.collider.attachedRigidbody;
            if (rb == null || rb.isKinematic) return;
            if (hit.moveDirection.y < -0.3f) return; // standing on it, not pushing it

            Vector3 dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            rb.AddForceAtPosition(dir * pushPower, hit.point, ForceMode.Impulse);
        }
    }
}
