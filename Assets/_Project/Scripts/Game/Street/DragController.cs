using System;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Turns the finger into lifting, carrying and letting go of debris.</summary>
    public sealed class DragController : MonoBehaviour
    {
        private const float LiftHeight = 1.5f;
        /// <summary>Extra reach for fingers, which are wider than a glass shard.</summary>
        private const float TouchRadius = 0.22f;

        private StreetCamera view;
        private DebrisField field;
        private IReadOnlyList<SortContainer> containers;
        private Sound sound;
        private ContactShadow shadow;
        private Bounds area;
        private MissionSession session;
        private DebrisPiece held;

        public event Action<DebrisPiece, SortContainer> Dropped;
        public event Action Pinned;

        /// <summary>The piece in the player's hand, or null.</summary>
        public DebrisPiece Held => held;

        public void Initialise(PointerInput input, StreetCamera camera, DebrisField debris, IReadOnlyList<SortContainer> bins, Sound audio, Bounds reach)
        {
            view = camera;
            field = debris;
            containers = bins;
            sound = audio;
            area = reach;
            shadow = new GameObject("ContactShadow").AddComponent<ContactShadow>();
            shadow.transform.SetParent(transform, false);
            input.Pressed += OnPressed;
            input.Moved += OnMoved;
            input.Released += OnReleased;
            input.Cancelled += OnCancelled;
        }

        /// <summary>Nothing can be lifted outside a session.</summary>
        public void Begin(MissionSession mission) => session = mission;

        public void End()
        {
            OnCancelled();
            session = null;
        }

        private void OnPressed(Vector2 screen)
        {
            if (session == null) return;
            DebrisPiece piece = PieceUnder(screen);
            if (piece == null) return;
            if (!session.CanLift(piece.Definition.Id))
            {
                field.RattleStack(piece);
                sound.Wrong();
                Pinned?.Invoke();
                return;
            }
            held = piece;
            shadow.Follow(piece);
            piece.Grab(Target(screen));
            sound.Pick();
            Haptics.Light();
        }

        private void OnMoved(Vector2 screen)
        {
            if (held == null) return;
            held.MoveTo(Target(screen));
            SortContainer under = ContainerUnder(screen);
            if (under != null) under.Hovered = true;
        }

        private void OnReleased(Vector2 screen)
        {
            if (held == null) return;
            DebrisPiece piece = Release();
            SortContainer container = ContainerUnder(screen);
            if (container == null) piece.ReturnHome();
            else Dropped?.Invoke(piece, container);
        }

        private void OnCancelled()
        {
            if (held != null) Release().ReturnHome();
        }

        private DebrisPiece Release()
        {
            DebrisPiece piece = held;
            held = null;
            shadow.Release();
            return piece;
        }

        private Vector3 Target(Vector2 screen) => area.ClosestPoint(view.OnPlane(screen, LiftHeight));

        private DebrisPiece PieceUnder(Vector2 screen)
        {
            Ray ray = view.View.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out RaycastHit hit, 60f) && hit.collider.TryGetComponent(out DebrisPiece exact)) return exact;
            RaycastHit[] near = Physics.SphereCastAll(ray, TouchRadius, 60f);
            return near.OrderBy(h => h.distance).Select(h => h.collider.GetComponent<DebrisPiece>()).FirstOrDefault(p => p != null);
        }

        /// <summary>Accepts both where the finger points and where the lifted piece appears to be.</summary>
        private SortContainer ContainerUnder(Vector2 screen)
        {
            SortContainer pointed = Nearest(view.OnPlane(screen, 0.5f));
            return pointed != null ? pointed : Nearest(view.OnPlane(screen, LiftHeight));
        }

        private SortContainer Nearest(Vector3 point) =>
            containers.Where(c => c.Catches(point)).OrderBy(c => (c.transform.position - point).sqrMagnitude).FirstOrDefault();
    }
}
