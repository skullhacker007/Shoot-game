using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Conquerror.Interaction.Demo
{
    [RequireComponent(typeof(CharacterController))]
    public class DemoFirstPersonController : MonoBehaviour
    {
        public Transform cameraPivot;
        public float moveSpeed = 4f;
        public float sprintMultiplier = 1.6f;
        public float lookSensitivity = 1f;
        public float gravity = -20f;

        CharacterController controller;
        float pitch;
        float verticalVelocity;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraPivot == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }
        }

        void Start()
        {
            SetCursorLocked(true);
        }

        void Update()
        {
            Vector2 move;
            Vector2 look;
            bool sprint;
            bool escape;
            bool click;
            ReadInput(out move, out look, out sprint, out escape, out click);

            if (escape) SetCursorLocked(false);
            else if (click && Cursor.lockState != CursorLockMode.Locked) SetCursorLocked(true);

            if (Cursor.lockState != CursorLockMode.Locked) look = Vector2.zero;

            transform.Rotate(0f, look.x * lookSensitivity, 0f);
            pitch = Mathf.Clamp(pitch - look.y * lookSensitivity, -85f, 85f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            Vector3 direction = transform.right * move.x + transform.forward * move.y;
            if (direction.sqrMagnitude > 1f) direction.Normalize();

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;

            float speed = moveSpeed * (sprint ? sprintMultiplier : 1f);
            controller.Move((direction * speed + Vector3.up * verticalVelocity) * Time.deltaTime);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        static void ReadInput(out Vector2 move, out Vector2 look, out bool sprint, out bool escape, out bool click)
        {
#if ENABLE_INPUT_SYSTEM
            move = Vector2.zero;
            look = Vector2.zero;
            sprint = false;
            escape = false;
            click = false;

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (keyboard != null)
            {
                move.x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                move.y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
                sprint = keyboard.leftShiftKey.isPressed;
                escape = keyboard.escapeKey.wasPressedThisFrame;
            }

            if (mouse != null)
            {
                look = mouse.delta.ReadValue() * 0.1f;
                click = mouse.leftButton.wasPressedThisFrame;
            }
#else
            move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2f;
            sprint = Input.GetKey(KeyCode.LeftShift);
            escape = Input.GetKeyDown(KeyCode.Escape);
            click = Input.GetMouseButtonDown(0);
#endif
        }
    }
}
