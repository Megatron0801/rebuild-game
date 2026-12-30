using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Frees a picture together with the part of the interface that shows it.</summary>
    public sealed class OwnedTexture : MonoBehaviour
    {
        public Texture2D Texture { get; set; }

        private void OnDestroy()
        {
            if (Texture != null) Destroy(Texture);
        }
    }
}
