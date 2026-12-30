using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// The recycling robot. Every movement is computed: he breathes, looks around or at what the
    /// player carries, blinks, swallows material and hops when a cube comes out.
    /// </summary>
    public sealed class Bolt : MonoBehaviour
    {
        private const float MaxYaw = 60f, MaxPitch = 22f, HopSeconds = 0.32f, JoySeconds = 1.6f, BlinkSeconds = 0.14f;

        /// <summary>Joints; each part hangs below its joint in the prefab.</summary>
        [SerializeField] private Transform body = null, head = null, eyes = null, lid = null, armLeft = null, armRight = null;

        private StreetProps props;
        private Effects effects;
        private Vector3 bodyRest;
        private Vector2 gaze, gazeSpeed, wander;
        private float nextGlance, nextBlink, lidUntil, lidAngle, hopStart = -9f, joyStart = -9f, effort;

        /// <summary>What he watches, or null to look around.</summary>
        public Transform Watching { get; set; }

        /// <summary>Set while he is processing material.</summary>
        public bool Working { get; set; }

        public Vector3 Mouth => lid.position;
        public float HeadTurn => gaze.x;

        public void Initialise(StreetProps library, Effects dust)
        {
            props = library;
            effects = dust;
        }

        public void Celebrate() => joyStart = Time.time;

        /// <summary>Throws a piece of debris from a container into his open lid.</summary>
        public IEnumerator Feed(GameObject debris, Vector3 from)
        {
            lidUntil = Time.time + 0.75f;
            GameObject bite = Instantiate(debris, from, Random.rotation, transform);
            Destroy(bite.GetComponent<Collider>());
            Watching = bite.transform;
            Quaternion turn = bite.transform.rotation;
            yield return Motion.Run(0.55f, t =>
            {
                bite.transform.SetPositionAndRotation(Vector3.Lerp(from, Mouth, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.3f), turn * Quaternion.Euler(t * 200f, t * 140f, 0f));
                bite.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 0.25f, t);
            });
            Watching = null;
            Destroy(bite);
            hopStart = Time.time;
        }

        /// <summary>A finished cube jumps out beside him and flies to where it is counted.</summary>
        public void Produce(int kind, Color colour, System.Func<Vector3> counter, System.Action counted)
        {
            hopStart = Time.time;
            Transform cube = Instantiate(props.cubes[kind], transform).transform;
            Vector3 from = transform.TransformPoint(new Vector3(0f, 0.35f, 0.45f)), to = transform.TransformPoint(new Vector3(Random.Range(-1.35f, -0.95f), 0f, Random.Range(-0.35f, 0.35f)));
            effects.Dust(from, colour, 5);
            StartCoroutine(Deliver(cube, from, to, counter, counted));
        }

        private static IEnumerator Deliver(Transform cube, Vector3 from, Vector3 to, System.Func<Vector3> counter, System.Action counted)
        {
            Vector3 full = cube.localScale * 1.2f;
            yield return Motion.Run(0.4f, t =>
            {
                cube.position = Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.8f);
                cube.localEulerAngles = new Vector3(0f, t * 180f, 0f);
                cube.localScale = full * Mathf.Lerp(0.6f, 1f, t);
            });
            yield return Motion.Run(0.55f, t =>
            {
                cube.position = Vector3.Lerp(to, counter(), t * t);
                cube.localEulerAngles = new Vector3(t * 220f, 180f + t * 260f, 0f);
                cube.localScale = full * Mathf.Lerp(1f, 0.8f, t);
            });
            Destroy(cube.gameObject);
            counted();
        }

        private void Awake()
        {
            bodyRest = body.localPosition;
            nextBlink = Time.time + 2f;
        }

        private void Update()
        {
            float now = Time.time, wave = Mathf.Sin(now * 2.1f);
            effort = Mathf.MoveTowards(effort, Working ? 1f : 0f, Time.deltaTime * 5f);
            float joy = Mathf.Clamp01((now - joyStart) / JoySeconds);
            float cheer = Mathf.Sin(joy * Mathf.PI);

            float hop = Mathf.Sin(Mathf.Clamp01((now - hopStart) / HopSeconds) * Mathf.PI) * 0.09f + Mathf.Abs(Mathf.Sin(joy * Mathf.PI * 2f)) * 0.14f;
            var shake = new Vector3(Mathf.Sin(now * 61f), Mathf.Abs(Mathf.Sin(now * 47f)), 0f) * (0.014f * effort);
            body.localPosition = bodyRest + Vector3.up * hop + shake;
            body.localScale = new Vector3(1f - wave * 0.006f, 1f + wave * 0.012f, 1f - wave * 0.006f);

            gaze = Vector2.SmoothDamp(gaze, Gaze(now), ref gazeSpeed, 0.16f);
            head.localRotation = Quaternion.Euler(gaze.y, gaze.x, Mathf.Sin(now * 1.3f) * 1.2f + cheer * 13f);

            if (now > nextBlink + BlinkSeconds) nextBlink = now + Random.Range(1.8f, 4.5f);
            float closed = Mathf.Sin(Mathf.Clamp01((now - nextBlink) / BlinkSeconds) * Mathf.PI);
            // Happy eyes are a little narrower.
            eyes.localScale = new Vector3(1f, Mathf.Max(0.08f, 1f - closed - cheer * 0.35f), 1f);

            lidAngle = Mathf.Lerp(lidAngle, now < lidUntil ? 75f : effort * (4f + 4f * Mathf.Sin(now * 30f)), 1f - Mathf.Exp(-16f * Time.deltaTime));
            lid.localRotation = Quaternion.Euler(-lidAngle, 0f, 0f);

            float pump = Mathf.Sin(now * 15f) * 24f * effort;
            armLeft.localRotation = Quaternion.Euler(wave * 2f + pump - cheer * 75f, 0f, 0f);
            armRight.localRotation = Quaternion.Euler(wave * 2f - pump - cheer * 75f, 0f, 0f);
        }

        /// <summary>Wanted turn (x) and nod (y) of the head in degrees.</summary>
        private Vector2 Gaze(float now)
        {
            if (Watching != null)
            {
                Vector3 to = transform.InverseTransformPoint(Watching.position) - transform.InverseTransformPoint(head.position);
                float turn = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, nod = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                return new Vector2(Mathf.Clamp(turn, -MaxYaw, MaxYaw), Mathf.Clamp(nod, -MaxPitch, MaxPitch));
            }
            if (now > nextGlance)
            {
                nextGlance = now + Random.Range(1.6f, 3.8f);
                wander = new Vector2(Random.Range(-16f, 22f), Random.Range(-5f, 5f));
            }
            return wander;
        }
    }
}
