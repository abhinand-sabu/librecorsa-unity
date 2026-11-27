using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LibreCorsa
{
    internal sealed class RaceTouchControl : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
    {
        private const float WheelRange = 180f;
        private const float PedalDeadZone = 0.08f;

        private int? pointer;
        private float? previousAngle;
        private float wheelDegrees;
        private bool wheel;
        private Func<bool> analog;
        private Action<float> changed;

        public float Value { get; private set; }

        public void Configure(bool steering, Func<bool> analogMode, Action<float> onChange)
        {
            wheel = steering;
            analog = analogMode;
            changed = onChange;
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pointer.HasValue || eventData.button != PointerEventData.InputButton.Left)
                return;
            pointer = eventData.pointerId;
            Apply(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (pointer == eventData.pointerId)
                Apply(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (pointer == eventData.pointerId)
                Cancel();
        }

        public void Cancel()
        {
            pointer = null;
            previousAngle = null;
            wheelDegrees = 0f;
            Set(0f);
        }

        private void OnDisable() => Cancel();

        private void Apply(PointerEventData eventData)
        {
            var rect = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rect, eventData.position, eventData.pressEventCamera, out Vector2 point))
                return;

            if (!wheel)
            {
                float relative = Mathf.InverseLerp(rect.rect.yMin, rect.rect.yMax, point.y);
                Set(analog() ? Mathf.Clamp01((relative - PedalDeadZone) / (1f - 2f * PedalDeadZone)) : 1f);
                return;
            }

            point -= rect.rect.center;
            float innerRadius = rect.rect.width * 0.16f;
            float? angle = point.sqrMagnitude < innerRadius * innerRadius
                ? null
                : Mathf.Atan2(-point.y, point.x) * Mathf.Rad2Deg;
            if (angle.HasValue && previousAngle.HasValue)
            {
                wheelDegrees = Mathf.Clamp(wheelDegrees + Mathf.DeltaAngle(previousAngle.Value, angle.Value), -WheelRange, WheelRange);
                Set(wheelDegrees / WheelRange);
            }
            previousAngle = angle;
        }

        private void Set(float value)
        {
            Value = value;
            changed?.Invoke(value);
        }
    }
}
