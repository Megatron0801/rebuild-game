using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Rebuild.Game
{
    /// <summary>
    /// Turns touches (or the mouse in the editor) into press, move and release for one finger, and
    /// zoom and turn for two. Presses that begin on the interface are ignored.
    /// </summary>
    public sealed class PointerInput : MonoBehaviour
    {
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private bool pressed, waitForRelease;

        public event Action<Vector2> Pressed;
        public event Action<Vector2> Moved;
        public event Action<Vector2> Released;
        /// <summary>The finger's press ended without a deliberate release.</summary>
        public event Action Cancelled;
        public event Action<float, float> Pinched;

        private void OnEnable() => EnhancedTouchSupport.Enable();
        private void OnDisable() => EnhancedTouchSupport.Disable();

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && enabled) Cancel(); // Unity calls this on a disabled component too.
        }

        private void Update()
        {
            var touches = Touch.activeTouches;
            if (touches.Count >= 2)
            {
                Cancel();
                waitForRelease = true;
                Pinch(touches[0], touches[1]);
                return;
            }
            bool down;
            Vector2 position;
            if (touches.Count == 1)
            {
                Touch touch = touches[0];
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    Cancel();
                    return;
                }
                down = !touch.ended;
                position = touch.screenPosition;
            }
            else
            {
                Mouse mouse = Mouse.current;
                down = mouse != null && mouse.leftButton.isPressed;
                position = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
                float scroll = mouse != null ? mouse.scroll.ReadValue().y : 0f;
                if (scroll != 0f) Pinched?.Invoke(1f + Mathf.Sign(scroll) * 0.08f, 0f);
            }
            Step(down, position);
        }

        /// <summary>Also called by the play test, so it drives the same path a finger does.</summary>
        public void Step(bool down, Vector2 position)
        {
            if (!down)
            {
                waitForRelease = false;
                if (!pressed) return;
                pressed = false;
                Released?.Invoke(position);
                return;
            }
            if (waitForRelease) return;
            if (pressed)
            {
                Moved?.Invoke(position);
                return;
            }
            if (OverInterface(position))
            {
                waitForRelease = true;
                return;
            }
            pressed = true;
            Pressed?.Invoke(position);
        }

        private void Cancel()
        {
            if (!pressed) return;
            pressed = false;
            Cancelled?.Invoke();
        }

        private void Pinch(Touch a, Touch b)
        {
            Vector2 now = b.screenPosition - a.screenPosition;
            Vector2 before = now - (b.delta - a.delta);
            if (now.magnitude < 20f || before.magnitude < 20f) return;
            Pinched?.Invoke(now.magnitude / before.magnitude, Vector2.SignedAngle(before, now));
        }

        private bool OverInterface(Vector2 position)
        {
            EventSystem events = EventSystem.current;
            if (events == null) return false;
            hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            return hits.Count > 0;
        }
    }
}
