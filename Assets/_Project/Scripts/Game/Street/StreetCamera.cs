using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The fixed-angle portrait camera of a street: it flies between framings and shakes on heavy drops.</summary>
    public sealed class StreetCamera : MonoBehaviour
    {
        /// <summary>How deep the ground runs per metre of picture height, at this angle, with room for what stands on it.</summary>
        private const float DepthPerHeight = 1.9f;

        /// <summary>The view along a street, used wherever a building is shown.</summary>
        public static readonly Quaternion StreetAngle = Quaternion.Euler(30f, 150f, 0f);

        [SerializeField] private Camera view = null;
        /// <summary>Wide pictures need a camera further away, or the ground in front would lie behind it.</summary>
        [SerializeField] private float distance = 20f;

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

        /// <summary>Fits a square picture around a point, for a photo.</summary>
        public void Frame(Vector3 at, float size)
        {
            Place(at, size);
            view.orthographicSize = size / 2f;
        }

        public Coroutine FlyTo(Vector3 to, float toWidth, float seconds, Quaternion? toAngle = null)
        {
            if (flight != null) StopCoroutine(flight);
            Vector3 from = focus;
            float fromWidth = width;
            Quaternion fromAngle = transform.rotation;
            flight = StartCoroutine(Motion.Run(seconds, t =>
            {
                float s = Motion.Smooth(t);
                if (toAngle.HasValue) transform.rotation = Quaternion.Slerp(fromAngle, toAngle.Value, s);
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
            if (view.orthographicSize * DepthPerHeight > distance - 1f || distance > 20f)
            {
                // As tight as possible: the shadow map is spread over everything between these planes.
                view.nearClipPlane = Mathf.Max(0.5f, distance - view.orthographicSize * DepthPerHeight - 2f);
                view.farClipPlane = distance + view.orthographicSize * DepthPerHeight + 2f;
            }
            Vector3 jolt = transform.up * (Mathf.Sin(Time.time * 70f) * shake);
            transform.position = focus - transform.forward * distance + jolt;
        }
    }
}
