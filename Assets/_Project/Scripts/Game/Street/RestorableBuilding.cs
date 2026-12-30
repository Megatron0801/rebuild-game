using System;
using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// A building with a ruined and a restored model. Restoring takes the ruin apart and puts the
    /// new parts in place from the ground up, tile by tile. The Assemble shader moves the parts;
    /// the model importer stores which part each vertex belongs to.
    /// </summary>
    public sealed class RestorableBuilding : MonoBehaviour
    {
        [Serializable]
        public struct Model
        {
            public GameObject root;
            public MeshRenderer body, glass, gold, glow;
            /// <summary>The body's material while its parts are moving.</summary>
            public Material moving;
        }

        private const float AssemblySeconds = 4.6f;
        private static readonly int Progress = Shader.PropertyToID("_Progress"), Emission = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Model ruined, restored;
        [SerializeField] private Material goldMoving = null;
        [SerializeField] private Atmosphere atmosphere = null;
        [SerializeField] private Collider ground = null;

        private Bounds bounds;
        private Color goldGlow;

        public Collider Ground => ground;

        /// <summary>How far the restoration has come while it runs, from 0 to 1.</summary>
        public float Restoration { get; private set; }

        public void Initialise(Model before, Model after, Material seam, Atmosphere air, Collider floor)
        {
            ruined = before;
            restored = after;
            goldMoving = seam;
            atmosphere = air;
            ground = floor;
        }

        public void Show(bool asRestored)
        {
            ruined.root.SetActive(!asRestored);
            restored.root.SetActive(asRestored);
            atmosphere.Blend(asRestored ? 1f : 0f);
            Restoration = asRestored ? 1f : 0f;
        }

        public IEnumerator Restore(Effects effects, Sound sound)
        {
            Material still = ruined.body.sharedMaterial, finished = restored.body.sharedMaterial, seam = restored.gold.sharedMaterial;
            // Copies, so that playing never changes the assets.
            var falling = new Material(ruined.moving);
            var rising = new Material(restored.moving);
            var shining = new Material(goldMoving);
            goldGlow = shining.GetColor(Emission);
            shining.SetFloat(Progress, 0f);
            ruined.body.sharedMaterial = falling;
            restored.body.sharedMaterial = rising;
            restored.gold.sharedMaterial = shining;
            rising.SetFloat(Progress, 0f);
            restored.glass.enabled = restored.glow.enabled = false;
            restored.root.SetActive(true);
            bounds = restored.body.bounds;

            float nextDust = 0f, nextKnock = 0f;
            yield return Motion.Run(AssemblySeconds, t =>
            {
                Restoration = t;
                falling.SetFloat(Progress, t);
                rising.SetFloat(Progress, t);
                atmosphere.Blend(Motion.Smooth(Mathf.InverseLerp(0.25f, 1f, t)));
                ruined.glass.enabled = t < 0.3f;
                restored.glass.enabled = t > 0.72f;
                if (t < 0.95f && Time.time >= nextDust)
                {
                    nextDust = Time.time + 0.04f;
                    effects.Dust(OnFront(t), new Color(0.87f, 0.81f, 0.7f), 5, 4f);
                }
                if (t < 0.92f && Time.time >= nextKnock)
                {
                    nextKnock = Time.time + UnityEngine.Random.Range(0.1f, 0.2f);
                    sound.Build();
                }
            });
            ruined.root.SetActive(false);
            restored.body.sharedMaterial = finished;

            // The gold runs along the old cracks, flares and calms down to its lasting glow.
            restored.glow.enabled = true;
            sound.Chime();
            yield return Motion.Run(1.3f, t =>
            {
                shining.SetFloat(Progress, Mathf.Clamp01(t * 1.5f));
                shining.SetColor(Emission, goldGlow * (1f + 7f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI)));
            });
            restored.gold.sharedMaterial = seam;
            ruined.body.sharedMaterial = still;
            Destroy(falling);
            Destroy(rising);
            Destroy(shining);
        }

        /// <summary>A random point on the two visible walls, at the height that is being built.</summary>
        private Vector3 OnFront(float t)
        {
            float along = UnityEngine.Random.value, y = Mathf.Lerp(0.3f, bounds.max.y * 0.8f, t);
            return UnityEngine.Random.value < 0.65f
                ? new Vector3(Mathf.Lerp(-3.4f, 3.4f, along), y, 3.2f)
                : new Vector3(-3.8f, y, Mathf.Lerp(-3f, 3f, along));
        }
    }
}
