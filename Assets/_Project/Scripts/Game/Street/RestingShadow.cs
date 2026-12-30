using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>A soft dark patch on the ground below a resting piece. It fades while the piece is away.</summary>
    public sealed class RestingShadow : MonoBehaviour
    {
        private const float Strength = 0.5f;

        private SpriteRenderer blot;
        private Transform piece;
        private Vector3 home;

        public static void Create(Transform parent, Collider piece, Collider ground)
        {
            Bounds box = piece.bounds;
            if (!ground.Raycast(new Ray(box.center, Vector3.down), out RaycastHit hit, 5f)) return;
            var shadow = new GameObject("RestingShadow").AddComponent<RestingShadow>();
            shadow.transform.SetParent(parent, false);
            shadow.transform.SetPositionAndRotation(hit.point + Vector3.up * 0.05f, Quaternion.Euler(90f, 0f, 0f));
            shadow.transform.localScale = new Vector3(box.size.x, box.size.z, 1f) * 1.5f;
            shadow.piece = piece.transform;
            shadow.home = piece.transform.position;
            shadow.blot = shadow.gameObject.AddComponent<SpriteRenderer>();
            shadow.blot.sprite = ContactShadow.Blot;
        }

        private void LateUpdate()
        {
            if (piece == null)
            {
                Destroy(gameObject);
                return;
            }
            float away = Vector3.Distance(piece.position, home);
            blot.color = new Color(0.05f, 0.06f, 0.09f, Strength * Mathf.Clamp01(1f - away * 2f));
        }
    }
}
