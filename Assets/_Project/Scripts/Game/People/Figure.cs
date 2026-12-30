using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    public enum Gesture
    {
        None,
        Wave,
        Point,
        Hammer,
        Cheer
    }

    /// <summary>
    /// Moves a person made of six parts: breathing, glances, walking, gestures and nods while talking.
    /// All of it is worked out from time, so every person can do everything.
    /// </summary>
    public sealed class Figure : MonoBehaviour
    {
        private const float StrideLength = 1.15f, Ease = 11f;

        [SerializeField] private Transform frame = null, head = null, armLeft = null, armRight = null, legLeft = null, legRight = null;

        private float seed, phase, pace, talkUntil;
        private Quaternion facing;

        public Gesture Gesture { get; set; }
        public bool Walking { get; private set; }

        public void Initialise(Transform all, Transform neck, Transform leftArm, Transform rightArm, Transform leftLeg, Transform rightLeg)
        {
            (frame, head, armLeft, armRight, legLeft, legRight) = (all, neck, leftArm, rightArm, leftLeg, rightLeg);
        }

        private void Awake()
        {
            seed = transform.GetSiblingIndex() * 7.3f + name.Length;
            facing = transform.rotation;
        }

        /// <summary>Turns towards a point.</summary>
        public void Face(Vector3 point, bool instantly = false)
        {
            Vector3 way = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (way.sqrMagnitude < 1e-6f) return;
            facing = Quaternion.LookRotation(way);
            if (instantly) transform.rotation = facing;
        }

        /// <summary>Nods along while a line is read.</summary>
        public void Talk(float seconds) => talkUntil = Time.time + seconds;

        /// <param name="speed">Metres per second in the size of the scene.</param>
        public IEnumerator WalkTo(Vector3 target, float speed)
        {
            Walking = true;
            Face(target);
            while ((transform.position - target).sqrMagnitude > 1e-5f)
            {
                float step = speed * Time.deltaTime;
                transform.position = Vector3.MoveTowards(transform.position, target, step);
                phase += step / (StrideLength * transform.lossyScale.y) * Mathf.PI * 2f;
                yield return null;
            }
            Walking = false;
        }

        private void Update()
        {
            float blend = 1f - Mathf.Exp(-Ease * Time.deltaTime), time = Time.time + seed;
            bool calm = GameSettings.ReducedMotion;
            transform.rotation = Quaternion.Slerp(transform.rotation, facing, blend * 0.7f);
            pace = Mathf.Lerp(pace, Walking ? 1f : 0f, blend);
            float swing = Mathf.Sin(phase) * pace, breath = Mathf.Sin(time * 1.9f);

            float hop = Gesture == Gesture.Cheer && !calm ? 0.09f * Mathf.Abs(Mathf.Sin(time * 6f)) : 0f;
            frame.localPosition = Vector3.up * (hop + 0.035f * pace * Mathf.Abs(Mathf.Cos(phase)));
            frame.localScale = new Vector3(1f, 1f + 0.008f * breath, 1f);
            frame.localRotation = Quaternion.Euler(4f * pace, 0f, 1.2f * Mathf.Sin(time * 0.7f) * (1f - pace));

            // Now and then a look to the side.
            float glance = calm || Walking ? 0f : Mathf.Clamp((Mathf.PerlinNoise(time * 0.23f, seed) - 0.5f) * 130f, -38f, 38f);
            float nod = Time.time < talkUntil ? 6f * Mathf.Sin(time * 7.5f) : 1.5f * breath;
            Turn(head, Quaternion.Euler(nod, glance, 0f), blend);

            Turn(legLeft, Quaternion.Euler(32f * swing, 0f, 0f), 1f);
            Turn(legRight, Quaternion.Euler(-32f * swing, 0f, 0f), 1f);
            Quaternion left = Quaternion.Euler(-28f * swing, 0f, -5f - breath), right = Quaternion.Euler(28f * swing, 0f, 5f + breath);
            switch (Gesture)
            {
                case Gesture.Wave:
                    right = Quaternion.Euler(0f, 0f, 150f + 18f * Mathf.Sin(time * 8f));
                    break;
                case Gesture.Point:
                    right = Quaternion.Euler(-88f + 2f * breath, 0f, 6f);
                    break;
                case Gesture.Hammer:
                    float stroke = Mathf.Repeat(time * 1.5f, 1f);
                    right = Quaternion.Euler(Mathf.Lerp(-145f, -55f, stroke < 0.65f ? 1f - stroke / 0.65f : (stroke - 0.65f) / 0.35f), 0f, 0f);
                    break;
                case Gesture.Cheer:
                    float shake = 12f * Mathf.Sin(time * 9f);
                    left = Quaternion.Euler(0f, 0f, -155f + shake);
                    right = Quaternion.Euler(0f, 0f, 155f + shake);
                    break;
            }
            Turn(armLeft, left, blend);
            Turn(armRight, right, blend);
        }

        private static void Turn(Transform joint, Quaternion to, float blend) => joint.localRotation = Quaternion.Slerp(joint.localRotation, to, blend);
    }
}
