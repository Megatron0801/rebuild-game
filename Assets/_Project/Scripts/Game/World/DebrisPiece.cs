using System.Collections;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// One piece of debris. It rests without physics, follows the finger as a physical body while
    /// dragged, and glides home if it is let go outside a container.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class DebrisPiece : MonoBehaviour
    {
        private Rigidbody body;
        private Collider shape;
        private Sound sound;
        private Vector3 home;
        private Quaternion homeRotation;
        private Vector3 target;
        private bool held;
        private float nextImpactTime;

        public DebrisDefinition Definition { get; private set; }
        public float Mass => body.mass;

        public static DebrisPiece Create(Props props, Sound sound, Transform parent, DebrisPlacement placement)
        {
            MaterialKind kind = placement.Definition.Kind;
            var root = new GameObject(placement.Definition.Id);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = placement.Position;
            root.transform.localEulerAngles = placement.Euler;
            Vector3 size = placement.Size;
            int seed = placement.Definition.Id.Length * 31 + (int)(placement.Position.x * 100f);
            Color color = Props.ColorOf(kind);
            switch (kind)
            {
                case MaterialKind.Wood:
                    props.Box(root.transform, "Plank", size, color, Vector3.zero);
                    props.Box(root.transform, "Plank", new Vector3(size.x * 0.82f, size.y * 0.5f, size.z * 0.5f), color * 0.82f, new Vector3(0.1f, size.y * 0.6f, 0.05f), new Vector3(0, 4, 0));
                    break;
                case MaterialKind.Metal:
                    float radius = size.y * 0.5f;
                    props.Part(root.transform, "Pipe", MeshBuilder.Cylinder(radius, radius, size.x, 10), props.Opaque(color), new Vector3(size.x * 0.5f, 0, 0), new Vector3(0, 0, 90));
                    for (int end = -1; end <= 1; end += 2)
                        props.Part(root.transform, "Flange", MeshBuilder.Cylinder(radius * 1.35f, radius * 1.35f, 0.12f, 10), props.Opaque(color * 0.75f), new Vector3(end * (size.x * 0.5f - 0.1f) + 0.06f, 0, 0), new Vector3(0, 0, 90));
                    break;
                case MaterialKind.Glass:
                    props.Part(root.transform, "Pane", MeshBuilder.Box(new Vector3(size.x * 0.9f, 0.05f, size.z * 0.9f), 0.01f), props.Transparent(new Color(color.r, color.g, color.b, 0.55f)), Vector3.zero);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        props.Box(root.transform, "Frame", new Vector3(size.x, 0.1f, 0.09f), Props.Hex(0xE8F3F1), new Vector3(0, 0, side * size.z * 0.46f), default, 0.02f);
                        props.Box(root.transform, "Frame", new Vector3(0.09f, 0.1f, size.z), Props.Hex(0xE8F3F1), new Vector3(side * size.x * 0.46f, 0, 0), default, 0.02f);
                    }
                    break;
                default:
                    props.Part(root.transform, "Slab", MeshBuilder.Box(size, 0.06f, 0.09f, seed), props.Opaque(color), Vector3.zero);
                    props.Part(root.transform, "Rebar", MeshBuilder.Cylinder(0.03f, 0.03f, 0.35f, 5), props.Opaque(Props.Hex(0x8A5A44)), new Vector3(size.x * 0.4f, 0.05f, 0.1f), new Vector3(0, 0, -80));
                    break;
            }

            // Fingers are wider than pipes, so the collider is a little generous.
            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x, Mathf.Max(size.y, 0.2f), Mathf.Max(size.z, 0.45f));
            return Attach(root, placement.Definition, 1f + placement.Definition.Amount * 0.4f, sound);
        }

        /// <summary>Makes a finished model with a collider draggable. Where it stands now is its home.</summary>
        public static DebrisPiece Attach(GameObject root, DebrisDefinition definition, float mass, Sound sound)
        {
            var piece = root.AddComponent<DebrisPiece>();
            piece.body = root.GetComponent<Rigidbody>();
            piece.body.isKinematic = true;
            piece.body.mass = mass;
            piece.body.angularDamping = 4f;
            piece.shape = root.GetComponent<Collider>();
            piece.sound = sound;
            piece.Definition = definition;
            piece.home = root.transform.position;
            piece.homeRotation = root.transform.rotation;
            return piece;
        }

        public void Grab(Vector3 at)
        {
            StopAllCoroutines();
            transform.localScale = Vector3.one;
            held = true;
            body.isKinematic = false;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            target = at;
            StartCoroutine(Motion.Run(0.16f, t => transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.07f, Motion.Back(t))));
        }

        public void MoveTo(Vector3 at) => target = at;

        public void ReturnHome()
        {
            held = false;
            Freeze();
            StopAllCoroutines();
            StartCoroutine(GlideHome());
        }

        /// <summary>Says "no" without words: the piece rattles in place.</summary>
        public void Rattle()
        {
            StopAllCoroutines();
            StartCoroutine(Motion.Run(0.3f, t =>
                transform.SetPositionAndRotation(home, homeRotation * Quaternion.Euler(0f, Mathf.Sin(t * 30f) * 5f * (1f - t), 0f))));
        }

        /// <summary>Drops into a container and disappears there.</summary>
        public IEnumerator DropInto(Vector3 mouth)
        {
            held = false;
            Freeze();
            shape.enabled = false;
            StopAllCoroutines();
            Vector3 from = transform.position;
            Quaternion turn = transform.rotation;
            yield return Motion.Run(0.28f, t =>
            {
                Vector3 position = Vector3.Lerp(from, mouth, t);
                position.y = Mathf.Lerp(from.y, mouth.y, t * t) + Mathf.Sin(t * Mathf.PI) * 0.4f;
                transform.SetPositionAndRotation(position, turn * Quaternion.Euler(t * 60f, t * 40f, 0f));
                transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.35f, t);
            });
            Destroy(gameObject);
        }

        private void FixedUpdate()
        {
            if (!held) return;
            // Heavier pieces lag further behind the finger, which gives them weight.
            float response = Mathf.Lerp(16f, 9f, Mathf.InverseLerp(1f, 4f, body.mass));
            body.linearVelocity = Vector3.ClampMagnitude((target - body.position) * response, 22f);
            // It leans into the movement but keeps the way it lay on the ground.
            Quaternion wanted = Quaternion.FromToRotation(Vector3.up, Vector3.up + body.linearVelocity * 0.03f) * homeRotation;
            Vector3 lean = (wanted * Quaternion.Inverse(body.rotation)).eulerAngles;
            for (int i = 0; i < 3; i++) lean[i] = Mathf.DeltaAngle(0f, lean[i]);
            body.angularVelocity = lean * (Mathf.Deg2Rad * 9f);
        }

        private void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (speed < 1.2f || Time.time < nextImpactTime) return;
            nextImpactTime = Time.time + 0.12f;
            sound.Impact(Definition.Kind, speed * 0.08f);
        }

        private void Freeze()
        {
            if (body.isKinematic) return;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            // Animations move the transform from here on. Interpolation would pull it back to an older physics pose.
            body.interpolation = RigidbodyInterpolation.None;
        }

        private IEnumerator GlideHome()
        {
            Vector3 from = transform.position, grown = transform.localScale;
            Quaternion turn = transform.rotation;
            yield return Motion.Run(0.3f, t =>
            {
                float s = Motion.Smooth(t);
                Vector3 position = Vector3.Lerp(from, home, s) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.3f);
                transform.SetPositionAndRotation(position, Quaternion.Slerp(turn, homeRotation, s));
                transform.localScale = Vector3.Lerp(grown, Vector3.one, s);
            });
            sound.Impact(Definition.Kind, 0.35f);
        }
    }
}
