using UnityEngine;

namespace Diagnoz
{
    // Mark II: капот, багажник и двери. Поворот вокруг pivot узла (localRotation), без Animator.
    // Ось задана в локальных координатах детали, знак угла выбран Editor-скриптом при сборке префаба.
    [DisallowMultipleComponent]
    public sealed class CarOpenable : MonoBehaviour
    {
        [SerializeField] private Transform part;
        [SerializeField] private string label;
        [SerializeField] private Vector3 localAxis = Vector3.right;
        [SerializeField] private float angle = 60f;          // со знаком
        [SerializeField] private float speed = 120f;         // градусов в секунду
        [SerializeField] private bool lockedInTutorial;      // двери и багажник: только после обучения
        [SerializeField] private Quaternion closedRotation = Quaternion.identity;
        private float current, target;

        public string Label => label;
        public bool LockedInTutorial => lockedInTutorial;
        public bool IsOpen => target > .5f;
        public bool Moving => !Mathf.Approximately(current, target);
        public Transform Part => part;

        public void Configure(Transform p, string text, Vector3 axis, float signedAngle, bool tutorialLock)
        {
            part = p; label = text; localAxis = axis.normalized; angle = signedAngle; lockedInTutorial = tutorialLock;
            closedRotation = p != null ? p.localRotation : Quaternion.identity;
            current = target = 0f;
        }

        public void SetOpen(bool open, bool instant = false)
        {
            target = open ? 1f : 0f;
            if (instant) { current = target; Apply(); }
        }

        public void Toggle() { SetOpen(!IsOpen); }

        // Положение детали при доле открытия t (0..1). Используется и Editor-скриптом для проверки знака угла.
        public Quaternion RotationAt(float t) => closedRotation * Quaternion.AngleAxis(angle * t, localAxis);

        private void Update()
        {
            if (!Moving) return;
            float step = Mathf.Abs(angle) > .01f ? speed * Time.deltaTime / Mathf.Abs(angle) : 1f;
            current = Mathf.MoveTowards(current, target, step);
            Apply();
        }

        private void Apply()
        {
            if (part == null) return;
            float t = current * current * (3f - 2f * current);   // плавный старт и остановка
            part.localRotation = RotationAt(t);
        }

        private void OnDisable() { if (part != null) { current = target = 0f; part.localRotation = closedRotation; } }
    }
}
