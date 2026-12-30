using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The fixed-angle portrait camera of a street: it flies between framings and shakes on heavy drops.</summary>
    public sealed class StreetCamera : MonoBehaviour
    {
        private const float Distance = 20f;

        [SerializeField] private Camera view = null;

        private Vector3 focus;
        private float width, shake;
        private Coroutine flight;

        public Camera View => view;
        public Vector3 Focus => focus;
        public float Width => width;

        public void Place(Vector3 at, float widthInMetres)
        {
            focus = at;
            width = widthInMetres;
            Apply();
        }

        public Coroutine FlyTo(Vector3 to, float toWidth, float seconds)
        {
            if (flight != null) StopCoroutine(flight);
            Vector3 from = focus;
            float fromWidth = width;
            flight = StartCoroutine(Motion.Run(seconds, t =>
            {
                float s = Motion.Smooth(t);
                Place(Vector3.Lerp(from, to, s), Mathf.Lerp(fromWidth, toWidth, s));
            }));
            return flight;
        }

        public void Shake(float strength)
        {
            if (!GameSettings.ReducedMotion) shake = Mathf.Max(shake, strength);
        }

        /// <summary>The point under a screen position on a horizontal plane.</summary>
        public Vector3 OnPlane(Vector2 screen, float height)
        {
            Ray ray = view.ScreenPointToRay(screen);
            return ray.GetPoint((height - ray.origin.y) / ray.direction.y);
        }

        private void LateUpdate()
        {
            if (shake <= 0f) return;
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 0.35f);
            Apply();
        }

        private void Apply()
        {
            // The width always fits; wide screens still show the whole height of the building.
            view.orthographicSize = Mathf.Max(width * 0.5f / view.aspect, width * 0.7f);
            Vector3 jolt = transform.up * (Mathf.Sin(Time.time * 70f) * shake);
            transform.position = focus - transform.forward * Distance + jolt;
        }
    }
}
