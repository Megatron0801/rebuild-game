using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The material's sign above a carried piece: the same sign as on its container and in the bar.</summary>
    public sealed class MaterialMark : MonoBehaviour
    {
        private const float Height = 1.15f, Size = 0.75f;

        private SpriteRenderer sign;
        private Transform piece, view;
        private float shownAt;

        private void Awake()
        {
            sign = gameObject.AddComponent<SpriteRenderer>();
            sign.sortingOrder = 10;
            sign.enabled = false;
        }

        public void Follow(DebrisPiece carried, Transform camera)
        {
            piece = carried.transform;
            view = camera;
            shownAt = Time.time;
            sign.sprite = Icons.For(carried.Definition.Kind);
        }

        public void Release()
        {
            piece = null;
            sign.enabled = false;
        }

        private void LateUpdate()
        {
            if (piece == null) return;
            sign.enabled = true;
            // Drawn close to the camera, so that nothing on the street covers it.
            transform.SetPositionAndRotation(piece.position + view.up * Height - view.forward * 6f, view.rotation);
            transform.localScale = Vector3.one * (Size * Mathf.Max(0.01f, Motion.Back(Mathf.Clamp01((Time.time - shownAt) / 0.2f))));
        }
    }
}
