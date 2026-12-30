using UnityEditor;

namespace Rebuild.EditorTools
{
    /// <summary>Builds every scene of the game in one go. Command line: -executeMethod Rebuild.EditorTools.SceneBuilder.Build</summary>
    public static class SceneBuilder
    {
        [MenuItem("RE:BUILD/Build all scenes")]
        public static void Build()
        {
            CastBuilder.Build();
            StreetBuilder.Build();
            DemolitionBuilder.Build();
            NetworkBuilder.Build();
            CityBuilder.Build();
            OpeningBuilder.Build();
            MenuBuilder.Build();
        }
    }
}
