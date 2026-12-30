using System;
using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// The crane with its wrecking ball. It is told where the ball hangs; cab, boom and cable follow,
    /// so they always fit together. What a hit does is decided elsewhere.
    /// </summary>
    public sealed class Crane : MonoBehaviour
    {
        private const float DriveSpeed = 7f, PullBack = 1.9f;

        [SerializeField] private Transform cab = null;
        /// <summary>Turns at the boom's foot; the model stands upright in it.</summary>
        [SerializeField] private Transform boom = null;
        [SerializeField] private Transform ball = null;
        [SerializeField] private Transform cable = null;
        [SerializeField] private float boomLength = 0f, ballRadius = 0f, hook = 0f;

        private Vector3 at;
        private float headX;

        public float BallRadius => ballRadius;
        public Vector3 Ball => at;
        public bool Swinging { get; private set; }

        public void Initialise(Transform turning, Transform leaning, Transform weight, Transform rope, float length, float radius, float hookHeight)
        {
            (cab, boom, ball, cable, boomLength, ballRadius, hook) = (turning, leaning, weight, rope, length, radius, hookHeight);
        }

        /// <param name="centre">The middle of the ball.</param>
        /// <param name="over">Where the head of the boom is, along the building.</param>
        public void Hold(Vector3 centre, float over)
        {
            at = centre;
            headX = over;
            var away = new Vector3(over - cab.position.x, 0f, centre.z - cab.position.z);
            cab.rotation = Quaternion.LookRotation(away);
            Vector3 foot = boom.position;
            away = new Vector3(over - foot.x, 0f, centre.z - foot.z);
            float reach = Mathf.Min(away.magnitude, boomLength * 0.96f);
            Vector3 along = away.normalized * reach + Vector3.up * Mathf.Sqrt(boomLength * boomLength - reach * reach);
            boom.rotation = Quaternion.FromToRotation(Vector3.up, along) * cab.rotation;
            Vector3 head = foot + along, down = (centre - head).normalized, eye = centre - down * hook;
            ball.SetPositionAndRotation(centre, Quaternion.FromToRotation(Vector3.down, down) * cab.rotation);
            cable.SetPositionAndRotation((head + eye) / 2f, Quaternion.FromToRotation(Vector3.up, head - eye));
            cable.localScale = new Vector3(0.07f, (head - eye).magnitude / 2f, 0.07f);
        }

        /// <summary>Drives along the building while the ball goes to its new place.</summary>
        public IEnumerator DriveTo(float x, Vector3 centre, float over)
        {
            Vector3 from = transform.position, to = new Vector3(x, from.y, from.z), ballFrom = at;
            float headFrom = headX;
            yield return Motion.Run(Mathf.Max(0.35f, Mathf.Abs(to.x - from.x) / DriveSpeed), t =>
            {
                float s = Motion.Smooth(t);
                transform.position = Vector3.Lerp(from, to, s);
                // Out of the way of the building while it passes in front.
                Vector3 path = Vector3.Lerp(ballFrom, centre, s) + new Vector3(0f, 0f, 2.6f * Mathf.Sin(t * Mathf.PI) * Mathf.Clamp01(Mathf.Abs(ballFrom.x - centre.x) / 4f));
                Hold(path, Mathf.Lerp(headFrom, over, s));
            });
        }

        /// <summary>Pulls back, strikes, tells the moment of the hit, and swings back to rest.</summary>
        /// <param name="contact">The middle of the ball as it touches.</param>
        public IEnumerator Swing(Vector3 contact, Action hit)
        {
            Swinging = true;
            Vector3 rest = at;
            float restHead = headX, outward = Mathf.Sign(rest.x - contact.x);
            Vector3 back = rest + new Vector3(outward * PullBack, 0.7f, 0f);
            // The head follows into the building only as far as it has to.
            float strikeHead = outward > 0f ? Mathf.Min(restHead, contact.x + 3f) : Mathf.Max(restHead, contact.x - 3f);
            yield return Motion.Run(0.5f, t => Hold(Vector3.Lerp(rest, back, Motion.Smooth(t)), restHead));
            yield return Motion.Run(0.3f, t =>
            {
                float s = t * t;
                Hold(Vector3.Lerp(back, contact, s) + Vector3.down * (0.35f * Mathf.Sin(s * Mathf.PI)), Mathf.Lerp(restHead, strikeHead, s));
            });
            hit();
            yield return Motion.Run(0.9f, t =>
            {
                float s = Motion.Smooth(t);
                Hold(Vector3.Lerp(contact, rest, s) + Vector3.right * (outward * 0.5f * Mathf.Sin(t * Mathf.PI * 2f) * (1f - t)), Mathf.Lerp(strikeHead, restHead, s));
            });
            Swinging = false;
        }
    }
}
