using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>The demolition levels of Green Valley, from first lesson to hardest. Tests solve every one.</summary>
    public static class DemolitionPlans
    {
        public static readonly IReadOnlyList<DemolitionPlan> All = new[]
        {
            // One hit at the foot brings the whole stair tower down.
            new DemolitionPlan("stairwell", 3,
                "w.w",
                "w.w",
                "www",
                "w.w"),
            // The strong pillar costs two hits: is it worth it?
            new DemolitionPlan("apartments", 6,
                "wwww",
                "wwww",
                "wSSw",
                "wwww",
                "S..S"),
            // The mural on the ground floor must not be touched, and nothing may fall with it.
            new DemolitionPlan("mural_wall", 5,
                "www.",
                "wSw.",
                "www.",
                "SwwP"),
            // Two wings lean on each other over the empty hall. The old stage front in the left wing stays.
            new DemolitionPlan("theatre", 8,
                "wwwww",
                "wS.Sw",
                "ww.ww",
                "PS.wS",
                "PS.SS"),
            // A stork nests on the pillar on the right.
            new DemolitionPlan("stork_nest", 6,
                "....P",
                "www.P",
                "wSw.P",
                "wwwwP",
                "S.S.P")
        };
    }
}
