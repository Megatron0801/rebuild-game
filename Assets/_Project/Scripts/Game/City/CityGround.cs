using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// The streets and the land around them exist ruined and restored in the same spot. Around every finished place the
    /// restored ones show, so colour spreads through the city from where the player worked.
    /// </summary>
    public sealed class CityGround : MonoBehaviour
    {
        /// <summary>Must match CITY_PLACES in the shader.</summary>
        private const int Places = 12;
        private static readonly int Healed = Shader.PropertyToID("_CityHealed"), Glow = Shader.PropertyToID("_CityGlow");

        private readonly Vector4[] circles = new Vector4[Places];

        /// <summary>The golden line along the border, from 0 to 1. It belongs only to the moment of spreading.</summary>
        public void Shine(float strength) => Shader.SetGlobalFloat(Glow, strength);

        /// <param name="radius">In metres of the scene; 0 leaves the ground ruined.</param>
        public void Heal(int place, Vector3 centre, float radius)
        {
            circles[place] = new Vector4(centre.x, centre.z, radius, 0f);
            Shader.SetGlobalVectorArray(Healed, circles);
        }
    }
}
