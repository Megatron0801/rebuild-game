namespace Rebuild.Core
{
    /// <summary>The four base materials. Values are stored in saves, so never renumber them.</summary>
    public enum MaterialKind
    {
        Wood = 0,
        Metal = 1,
        Glass = 2,
        Concrete = 3
    }

    public static class MaterialKinds
    {
        public const int Count = 4;
    }
}
