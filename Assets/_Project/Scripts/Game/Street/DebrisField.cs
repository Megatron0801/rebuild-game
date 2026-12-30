using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The debris lying on the street during a mission.</summary>
    public sealed class DebrisField : MonoBehaviour
    {
        private readonly Dictionary<string, DebrisPiece> pieces = new Dictionary<string, DebrisPiece>();

        private Material rim;

        public void Spawn(StreetMission mission, MissionDefinition definition, Sound sound, Collider ground)
        {
            Clear();
            rim = mission.library.rim;
            foreach (StreetMission.Piece placed in mission.pieces)
            {
                DebrisLibrary.Entry entry = mission.library.Find(placed.debris);
                GameObject body = Instantiate(entry.prefab, placed.position, placed.rotation, transform);
                body.name = placed.id;
                DebrisPiece piece = DebrisPiece.Attach(body, definition.Debris.First(d => d.Id == placed.id), entry.mass, sound);
                // A held piece must never catch on the building. The drag area keeps it in front instead.
                Physics.IgnoreCollision(body.GetComponent<Collider>(), ground);
                pieces.Add(placed.id, piece);
                RestingShadow.Create(transform, body.GetComponent<Collider>(), ground);
            }
        }

        /// <summary>Gives every piece that can be lifted now its quiet glow.</summary>
        public void MarkFree(MissionSession session)
        {
            foreach (DebrisPiece piece in pieces.Values)
            {
                var skin = piece.GetComponent<MeshRenderer>();
                bool free = session.CanLift(piece.Definition.Id), marked = skin.sharedMaterials.Length > 1;
                if (free == marked) continue;
                skin.sharedMaterials = free ? new[] { skin.sharedMaterial, rim } : new[] { skin.sharedMaterial };
            }
        }

        public DebrisPiece FirstFree(MissionSession session) =>
            pieces.Values.FirstOrDefault(p => session.CanLift(p.Definition.Id));

        public void Remove(DebrisPiece piece) => pieces.Remove(piece.Definition.Id);

        /// <summary>Shakes a pinned piece together with everything that lies on it.</summary>
        public void RattleStack(DebrisPiece piece)
        {
            piece.Rattle();
            foreach (string above in piece.Definition.RestingUnder)
                if (pieces.TryGetValue(above, out DebrisPiece blocker)) blocker.Rattle();
        }

        public void Clear()
        {
            foreach (DebrisPiece piece in pieces.Values) Destroy(piece.gameObject);
            pieces.Clear();
        }
    }
}
