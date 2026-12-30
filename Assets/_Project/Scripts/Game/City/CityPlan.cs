using System;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The city's places as the editor read them from Data/city.json.</summary>
    public sealed class CityPlan : ScriptableObject
    {
        [Serializable]
        public struct Place
        {
            public string id;
            public WorkKind work;
            public string[] opensAfter;
        }

        public Place[] places;

        public IEnumerable<CitySite> Sites() => places.Select(p => new CitySite(p.id, p.work, p.opensAfter));
    }
}
