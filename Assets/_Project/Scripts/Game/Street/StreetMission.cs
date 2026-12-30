using System;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>A clearing mission as data: what lies where, what pins what, and the rewards.</summary>
    public sealed class StreetMission : ScriptableObject
    {
        [Serializable]
        public sealed class Piece
        {
            public string id;
            public string debris;
            public Vector3 position;
            public Quaternion rotation;
            public string[] restingUnder;
        }

        public string id;
        public float parSeconds;
        public int maxWaste;
        public int gold;
        public int experience;
        public DebrisLibrary library;
        public Piece[] pieces = Array.Empty<Piece>();

        public MissionDefinition Define() => new MissionDefinition(id, pieces.Select(p =>
        {
            DebrisLibrary.Entry entry = library.Find(p.debris);
            return new DebrisDefinition(p.id, entry.kind, entry.amount, p.restingUnder);
        }).ToList(), parSeconds, maxWaste, gold, experience);
    }
}
