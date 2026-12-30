using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Orthographic camera with limited pan, zoom and turn.</summary>
    public sealed class IsoCamera : MonoBehaviour
    {
        private const float Pitch = 42f, HomeYaw = 24f, YawLimit = 30f, MinSize = 5f, MaxSize = 13f, Distance = 40f;

        private float yaw = HomeYaw;
        private Coroutine flight;

        public Camera View { get; private set; }
        public Vector3 Focus { get; private set; }

        public void Initialise(Camera view)
        {
            View = view;
            view.orthographic = true;
            view.nearClipPlane = 1f;
            view.farClipPlane = 100f;
            view.clearFlags = CameraClearFlags.SolidColor;
        }

        /// <summary>Half the height that shows the given width, so narrow phones see the whole yard.</summary>
        public float SizeForWidth(float width) => Mathf.Clamp(width * 0.5f / View.aspect, MinSize, MaxSize);

        public void Pan(Vector2 fromScreen, Vector2 toScreen)
        {
            Cancel();
            Vector3 focus = Focus + OnPlane(fromScreen, 0f) - OnPlane(toScreen, 0f);
            Place(focus, View.orthographicSize);
        }

        public void ZoomAndTurn(float zoom, float turn)
        {
            Cancel();
            yaw = Mathf.Clamp(yaw + turn, HomeYaw - YawLimit, HomeYaw + YawLimit);
            Place(Focus, View.orthographicSize / Mathf.Max(0.5f, zoom));
        }

        public Coroutine FlyTo(Vector3 focus, float size, float seconds)
        {
            Cancel();
            flight = StartCoroutine(Fly(focus, size, seconds));
            return flight;
        }

        public void Place(Vector3 focus, float size)
        {
            Focus = new Vector3(Mathf.Clamp(focus.x, -6f, 6f), 0f, Mathf.Clamp(focus.z, -5f, 6f));
            View.orthographicSize = Mathf.Clamp(size, MinSize, MaxSize);
            transform.rotation = Quaternion.Euler(Pitch, yaw, 0f);
            transform.position = Focus - transform.forward * Distance;
        }

        /// <summary>The point under a screen position on a horizontal plane.</summary>
        public Vector3 OnPlane(Vector2 screen, float height)
        {
            Ray ray = View.ScreenPointToRay(screen);
            return ray.GetPoint((height - ray.origin.y) / ray.direction.y);
        }

        private IEnumerator Fly(Vector3 focus, float size, float seconds)
        {
            Vector3 from = Focus;
            float fromSize = View.orthographicSize, fromYaw = yaw;
            yield return Motion.Run(seconds, t =>
            {
                float s = Motion.Smooth(t);
                yaw = Mathf.Lerp(fromYaw, HomeYaw, s);
                Place(Vector3.Lerp(from, focus, s), Mathf.Lerp(fromSize, size, s));
            });
            flight = null;
        }

        private void Cancel()
        {
            if (flight != null) StopCoroutine(flight);
            flight = null;
        }
    }
}
