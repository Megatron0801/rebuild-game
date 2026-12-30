using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// Base materials and font. They are assets, not runtime Shader.Find calls, so that the
    /// Android build keeps the shader variants the game needs.
    /// </summary>
    [CreateAssetMenu(menuName = "RE:BUILD/Art Library")]
    public sealed class ArtLibrary : ScriptableObject
    {
        public Material opaque;
        public Material transparent;
        public Material emissive;
        public Material particle;
        public Font font;
    }
}
