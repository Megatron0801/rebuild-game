using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>A soft blot under a lifted piece, so the player can read where it hovers.</summary>
    public sealed class ContactShadow : MonoBehaviour
    {
        private const int IgnoreRaycastLayer = 2;

        private SpriteRenderer blot;
        private DebrisPiece piece;
        private Vector2 extent;

        private static Sprite blotSprite;

        /// <summary>A round patch that is dark in the middle and soft at the edge.</summary>
        public static Sprite Blot
        {
            get
            {
                if (blotSprite != null) return blotSprite;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float distance = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude / (size / 2f);
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Motion.Smooth(Mathf.Clamp01(1f - distance))));
                    }
                texture.Apply(false, true);
                return blotSprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
            }
        }

        private void Awake()
        {
            blot = gameObject.AddComponent<SpriteRenderer>();
            blot.sprite = Blot;
            blot.enabled = false;
        }

        public void Follow(DebrisPiece lifted)
        {
            piece = lifted;
            // The layer keeps the piece from casting the blot onto itself.
            piece.gameObject.layer = IgnoreRaycastLayer;
            Vector3 size = piece.GetComponent<Collider>().bounds.size;
            extent = new Vector2(size.x, size.z) * 1.35f;
        }

        public void Release()
        {
            if (piece != null) piece.gameObject.layer = 0;
            piece = null;
        }

        private void LateUpdate()
        {
            blot.enabled = piece != null && Physics.Raycast(piece.transform.position, Vector3.down, out RaycastHit hit, 6f) && Place(hit);
        }

        private bool Place(RaycastHit hit)
        {
            transform.SetPositionAndRotation(hit.point + Vector3.up * 0.03f, Quaternion.Euler(90f, 0f, 0f));
            transform.localScale = new Vector3(extent.x, extent.y, 1f) * (1f + hit.distance * 0.12f);
            blot.color = new Color(0.06f, 0.07f, 0.1f, Mathf.Lerp(0.6f, 0.3f, hit.distance / 3f));
            return true;
        }
    }
}
