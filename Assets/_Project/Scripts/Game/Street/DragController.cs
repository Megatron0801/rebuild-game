using System;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// Turns the finger into lifting, carrying and letting go of debris. The piece always hangs exactly
    /// under the finger, and the container seen there lights up and is the one that receives it.
    /// </summary>
    public sealed class DragController : MonoBehaviour
    {
        private const float LiftHeight = 1.5f;
        /// <summary>Extra reach for fingers, which are wider than a glass shard.</summary>
        private const float TouchRadius = 0.22f;
        /// <summary>Part of the screen's width a piece must travel first, so that a mere tap never sorts it.</summary>
        private const float MinimumTravel = 0.05f;
        /// <summary>How far beside a container, in metres, a piece may still be let go.</summary>
        private const float DropMargin = 0.35f;

        private StreetCamera view;
        private DebrisField field;
        private IReadOnlyList<SortContainer> containers;
        private Sound sound;
        private ContactShadow shadow;
        private MaterialMark mark;
        private float wall;
        private MissionSession session;
        private DebrisPiece held;
        private Vector2 finger, pressedAt;
        private bool carried;

        public event Action<DebrisPiece, SortContainer> Dropped;
        public event Action Pinned;

        /// <summary>The piece in the player's hand, or null.</summary>
        public DebrisPiece Held => held;

        /// <summary>The container that is lit now, which is the one that receives the piece.</summary>
        public SortContainer Over { get; private set; }

        /// <param name="wallZ">Pieces stay on the street side of this line, so they never enter the building.</param>
        public void Initialise(PointerInput input, StreetCamera camera, DebrisField debris, IReadOnlyList<SortContainer> bins, Sound audio, float wallZ)
        {
            view = camera;
            field = debris;
            containers = bins;
            sound = audio;
            wall = wallZ;
            shadow = Child<ContactShadow>("ContactShadow");
            mark = Child<MaterialMark>("MaterialMark");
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

        private T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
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
            pressedAt = screen;
            carried = false;
            shadow.Follow(piece);
            mark.Follow(piece, view.View.transform);
            piece.Grab(Target(screen));
            Carry(screen);
            sound.Pick();
            Haptics.Light();
        }

        private void OnMoved(Vector2 screen)
        {
            if (held != null) Carry(screen);
        }

        // The finger may rest while the camera still moves, so the answer is renewed every frame.
        private void Update()
        {
            if (held != null) Carry(finger);
        }

        private void Carry(Vector2 screen)
        {
            finger = screen;
            held.MoveTo(Target(screen));
            carried |= Vector2.Distance(screen, pressedAt) > MinimumTravel * Screen.width;
            SortContainer under = carried ? ContainerUnder(screen) : null;
            if (under != Over && under != null) Haptics.Light();
            Over = under;
            if (Over != null) Over.Hovered = true;
        }

        private void OnReleased(Vector2 screen)
        {
            if (held == null) return;
            Carry(screen);
            SortContainer receiver = Over;
            DebrisPiece piece = Release();
            if (receiver == null) piece.ReturnHome();
            else Dropped?.Invoke(piece, receiver);
        }

        private void OnCancelled()
        {
            if (held != null) Release().ReturnHome();
        }

        private DebrisPiece Release()
        {
            DebrisPiece piece = held;
            held = null;
            Over = null;
            shadow.Release();
            mark.Release();
            return piece;
        }

        /// <summary>The point under the finger at carrying height, or higher up in front of the wall. Never beside the finger.</summary>
        private Vector3 Target(Vector2 screen)
        {
            Vector3 point = view.OnPlane(screen, LiftHeight);
            if (point.z >= wall) return point;
            Ray ray = view.View.ScreenPointToRay(screen);
            return ray.GetPoint((wall - ray.origin.z) / ray.direction.z);
        }

        private DebrisPiece PieceUnder(Vector2 screen)
        {
            Ray ray = view.View.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out RaycastHit hit, 60f) && hit.collider.TryGetComponent(out DebrisPiece exact)) return exact;
            RaycastHit[] near = Physics.SphereCastAll(ray, TouchRadius, 60f);
            return near.OrderBy(h => h.distance).Select(h => h.collider.GetComponent<DebrisPiece>()).FirstOrDefault(p => p != null);
        }

        /// <summary>The container seen under the finger: the front one if two overlap, else a very near one.</summary>
        private SortContainer ContainerUnder(Vector2 screen)
        {
            Ray ray = view.View.ScreenPointToRay(screen);
            SortContainer seen = null, near = null;
            float front = float.MaxValue, least = float.MaxValue;
            foreach (SortContainer container in containers)
            {
                Bounds box = container.Box;
                if (box.IntersectRay(ray, out float depth) && depth < front) (seen, front) = (container, depth);
                float beside = Vector2.Distance(screen, view.View.WorldToScreenPoint(box.center));
                box.Expand(DropMargin * 2f);
                if (box.IntersectRay(ray) && beside < least) (near, least) = (container, beside);
            }
            return seen != null ? seen : near;
        }
    }
}
