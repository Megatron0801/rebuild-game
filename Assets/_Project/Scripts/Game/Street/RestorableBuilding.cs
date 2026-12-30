using System;
using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// A building with a ruined and a restored model. Restoring takes the ruin apart and puts the
    /// new parts in place from the ground up, tile by tile, and may stop half way: below the line
    /// stands the new building, above it still the ruin. The Assemble shader moves the parts; the
    /// model importer stores which part each vertex belongs to.
    /// </summary>
    public sealed class RestorableBuilding : MonoBehaviour
    {
        [Serializable]
        public struct Model
        {
            public GameObject root;
            public MeshRenderer body;
            /// <summary>Only the detailed models have these.</summary>
            public MeshRenderer glass, gold, glow;
            /// <summary>The body's material while its parts are moving.</summary>
            public Material moving;
        }

        private const float AssemblySeconds = 5.2f, MovingWindow = 0.24f, RestingWindow = 0.002f, GlassAt = 0.6f;
        private static readonly int Moment = Shader.PropertyToID("_Progress"), Window = Shader.PropertyToID("_Window"), Emission = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Model ruined, restored;
        [SerializeField] private Material goldMoving = null;
        [SerializeField] private Atmosphere atmosphere = null;
        [SerializeField] private Collider ground = null;
        /// <summary>The ruin was taken down before; the new building rises from the bare ground.</summary>
        [SerializeField] private bool bare = false;

        private Material still, finished, falling, rising;
        private Scaffold scaffold;

        public Collider Ground => ground;

        /// <summary>How much of the building stands again, from 0 to 1.</summary>
        public float Restoration { get; private set; }

        public void Initialise(Model before, Model after, Material seam, Atmosphere air, Collider floor, bool ruinIsGone = false)
        {
            ruined = before;
            restored = after;
            goldMoving = seam;
            atmosphere = air;
            ground = floor;
            bare = ruinIsGone;
        }

        private void Awake()
        {
            still = ruined.body.sharedMaterial;
            finished = restored.body.sharedMaterial;
            // Copies, so that playing never changes the assets.
            falling = new Material(ruined.moving);
            rising = new Material(restored.moving);
        }

        private void OnDestroy()
        {
            Destroy(falling);
            Destroy(rising);
        }

        /// <param name="share">0 is the ruin, 1 the finished building; anything between stands half built in its scaffold.</param>
        public void Show(float share)
        {
            bool partly = share > 0f && share < 1f;
            ruined.root.SetActive(share < 1f && !bare);
            restored.root.SetActive(share > 0f);
            ruined.body.sharedMaterial = partly ? falling : still;
            restored.body.sharedMaterial = partly ? rising : finished;
            foreach (Renderer late in new Renderer[] { restored.gold, restored.glow }) Turn(late, share >= 1f);
            SetWindow(RestingWindow);
            Set(share);
            Scaffolding(partly ? share : 0f);
        }

        private void Set(float t)
        {
            Restoration = t;
            falling.SetFloat(Moment, t);
            rising.SetFloat(Moment, t);
            atmosphere.Blend(Motion.Smooth(Mathf.InverseLerp(0.25f, 1f, t)));
            Turn(ruined.glass, t < 0.3f);
            Turn(restored.glass, t > GlassAt);
        }

        private void SetWindow(float width)
        {
            falling.SetFloat(Window, width);
            rising.SetFloat(Window, width);
        }

        private static void Turn(Renderer part, bool on)
        {
            if (part != null) part.enabled = on;
        }

        private void Scaffolding(float share)
        {
            if (scaffold != null) Destroy(scaffold.gameObject);
            scaffold = null;
            if (share <= 0f) return;
            Bounds box = restored.body.bounds;
            scaffold = Scaffold.Create(transform, box, Mathf.Lerp(box.min.y, box.max.y, share), finished.shader);
        }

        /// <summary>Goes on from where the building stands now.</summary>
        public IEnumerator Restore(float to, Effects effects, Sound sound)
        {
            float from = Restoration;
            Scaffolding(0f);
            restored.root.SetActive(true);
            ruined.body.sharedMaterial = falling;
            restored.body.sharedMaterial = rising;
            Turn(restored.gold, false);
            Turn(restored.glow, false);
            Bounds bounds = restored.body.bounds;
            if (from > 0f) yield return Motion.Run(0.4f, t => SetWindow(Mathf.Lerp(RestingWindow, MovingWindow, t)));
            SetWindow(MovingWindow);

            float nextDust = 0f, nextKnock = 0f;
            yield return Motion.Run(AssemblySeconds * (to - from), s =>
            {
                float t = Mathf.Lerp(from, to, s);
                Set(t);
                if (t < 0.95f && Time.time >= nextDust)
                {
                    nextDust = Time.time + 0.04f;
                    effects.Dust(OnFront(bounds, t), new Color(0.87f, 0.81f, 0.7f), 5, 4f);
                }
                if (t < 0.92f && Time.time >= nextKnock)
                {
                    nextKnock = Time.time + UnityEngine.Random.Range(0.1f, 0.2f);
                    sound.Build();
                }
            });
            if (to < 1f)
            {
                yield return Motion.Run(0.5f, t => SetWindow(Mathf.Lerp(MovingWindow, RestingWindow, t)));
                Show(to);
                yield break;
            }
            Show(1f);
            sound.Chime();
            if (restored.gold != null) yield return FillCracks();
        }

        /// <summary>The gold runs along the old cracks, flares and calms down to its lasting glow.</summary>
        private IEnumerator FillCracks()
        {
            Material seam = restored.gold.sharedMaterial;
            var shining = new Material(goldMoving);
            Color glow = shining.GetColor(Emission);
            restored.gold.sharedMaterial = shining;
            yield return Motion.Run(1.3f, t =>
            {
                shining.SetFloat(Moment, Mathf.Clamp01(t * 1.5f));
                shining.SetColor(Emission, glow * (1f + 7f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI)));
            });
            restored.gold.sharedMaterial = seam;
            Destroy(shining);
        }

        /// <summary>A random point on the two visible walls, at the height that is being built.</summary>
        private static Vector3 OnFront(Bounds bounds, float t)
        {
            float along = UnityEngine.Random.value, y = Mathf.Lerp(0.3f, bounds.max.y * 0.8f, t);
            return UnityEngine.Random.value < 0.65f
                ? new Vector3(Mathf.Lerp(-3.4f, 3.4f, along), y, 3.2f)
                : new Vector3(-3.8f, y, Mathf.Lerp(-3f, 3f, along));
        }
    }
}
