using UnityEngine;
using UnityEngine.InputSystem;

namespace Diagnoz
{
    // Ходьба от первого лица. RC3: одной мышью — колёсико = шаг, зажатое колёсико/ПКМ + мышь = обзор;
    // дубли с клавиатуры: WASD, Shift — быстрее. Камера одна: в режиме ходьбы
    // её ставит этот компонент, в режиме осмотра — OrbitCamera (WorkshopDirector переключает).
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform head;
        [SerializeField] private float walkSpeed = 2.3f, runSpeed = 3.8f, lookSensitivity = .085f;
        [SerializeField] private float minPitch = -70f, maxPitch = 75f, gravity = -18f;
        private CharacterController body;
        private Vector3 spawnPosition;
        private float spawnYaw, yaw, pitch, verticalSpeed;
        private bool control, pointerFree = true;
        private float pendingStep;
        [SerializeField] private float stepLength = .55f, stepSpeed = 2.6f, maxPendingStep = 1.65f;
        public bool Looking { get; private set; }
        public float LookTravel { get; private set; }   // суммарный поворот обзора, градусы (для обучения)
        public bool CameraAttached { get; set; } = true;
        public Camera ViewCamera => viewCamera;

        public void Configure(Camera cam, Transform headPivot) { viewCamera = cam; head = headPivot; }

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            spawnPosition = transform.position; spawnYaw = transform.eulerAngles.y;
            yaw = spawnYaw; pitch = 8f;
        }

        // RC3: pointerFree = курсор не над интерфейсом (тогда колёсико и зажатие кнопки относятся к миру).
        public void SetControl(bool value, bool pointerFree = true) { control = value; this.pointerFree = pointerFree; }

        public void ResetToSpawn()
        {
            body.enabled = false;
            transform.SetPositionAndRotation(spawnPosition, Quaternion.Euler(0, spawnYaw, 0));
            body.enabled = true;
            yaw = spawnYaw; pitch = 8f; verticalSpeed = 0; pendingStep = 0; Looking = false;
            SnapCamera();
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            Vector3 move = Vector3.zero;
            bool active = control && Application.isFocused;
            if (active && mouse != null)
            {
                // Обзор: зажатое колёсико или ПКМ. Начать поворот можно только не над интерфейсом.
                bool button = mouse.middleButton.isPressed || mouse.rightButton.isPressed;
                bool pressed = mouse.middleButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
                if (!button) Looking = false;
                else if (!Looking && pressed && pointerFree) Looking = true;
                if (Looking)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    yaw = Mathf.Repeat(yaw + d.x * lookSensitivity, 360f);
                    pitch = Mathf.Clamp(pitch - d.y * lookSensitivity, minPitch, maxPitch);
                    LookTravel += (Mathf.Abs(d.x) + Mathf.Abs(d.y)) * lookSensitivity;
                }
                // Шаг колёсиком: вперёд/назад по направлению взгляда (по горизонтали), со столкновениями.
                float scroll = mouse.scroll.ReadValue().y;
                if ((pointerFree || Looking) && Mathf.Abs(scroll) > .01f)
                    pendingStep = Mathf.Clamp(pendingStep + Mathf.Sign(scroll) * stepLength, -maxPendingStep, maxPendingStep);
            }
            else { Looking = false; }
            if (!active) pendingStep = 0;
            if (active && keys != null)
            {
                float x = (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
                float z = (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
                Vector3 input = Vector3.ClampMagnitude(new Vector3(x, 0, z), 1f);
                float speed = keys.leftShiftKey.isPressed ? runSpeed : walkSpeed;
                move = Quaternion.Euler(0, yaw, 0) * input * speed;
            }
            float step = Mathf.MoveTowards(0, pendingStep, stepSpeed * Time.deltaTime);
            pendingStep -= step;
            verticalSpeed = body.isGrounded ? -1f : verticalSpeed + gravity * Time.deltaTime;
            Vector3 delta = move * Time.deltaTime + Quaternion.Euler(0, yaw, 0) * Vector3.forward * step;
            delta.y = verticalSpeed * Time.deltaTime;
            CollisionFlags hit = body.Move(delta);
            if ((hit & CollisionFlags.Sides) != 0) pendingStep = 0;   // упёрлись — остаток шага отменяется
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (transform.position.y < -2f) ResetToSpawn();   // страховка от провала под пол
        }

        private void LateUpdate() { if (CameraAttached) SnapCamera(); }

        private void SnapCamera()
        {
            if (head == null || viewCamera == null) return;
            head.localRotation = Quaternion.Euler(pitch, 0, 0);
            viewCamera.transform.SetPositionAndRotation(head.position, head.rotation);
        }
    }
}
