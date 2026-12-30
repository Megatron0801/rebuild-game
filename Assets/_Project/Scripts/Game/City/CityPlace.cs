using System;
using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>One place of the city with its ruined and its restored building.</summary>
    public sealed class CityPlace : MonoBehaviour
    {
        private const float Seconds = 3.4f;
        private static readonly int Moment = Shader.PropertyToID("_Progress");

        [SerializeField] private string id = null;
        [SerializeField] private MeshRenderer ruined = null, restored = null;
        [SerializeField] private Material falling = null, rising = null;

        public string Id => id;

        /// <summary>A point just above the building that stands now.</summary>
        public Vector3 Top
        {
            get
            {
                Bounds box = (restored.enabled ? restored : ruined).bounds;
                return new Vector3(transform.position.x, box.max.y + 0.25f, transform.position.z);
            }
        }

        /// <summary>The middle of the building, a little below its half height.</summary>
        public Vector3 Middle => new Vector3(transform.position.x, restored.bounds.max.y * 0.42f, transform.position.z);

        public void Initialise(string site, MeshRenderer before, MeshRenderer after, Material apart, Material together)
        {
            id = site;
            ruined = before;
            restored = after;
            falling = apart;
            rising = together;
        }

        public void Show(bool asRestored)
        {
            ruined.enabled = !asRestored;
            restored.enabled = asRestored;
        }

        /// <param name="step">Called every frame with the share that is done.</param>
        public IEnumerator Restore(Effects effects, Sound sound, Action<float> step)
        {
            Material before = ruined.sharedMaterial, after = restored.sharedMaterial;
            // Copies, so that playing never changes the assets.
            Material apart = ruined.sharedMaterial = new Material(falling), together = restored.sharedMaterial = new Material(rising);
            apart.SetFloat(Moment, 0f);
            together.SetFloat(Moment, 0f);
            ruined.enabled = restored.enabled = true;
            Bounds box = restored.bounds;
            float nextKnock = 0f;
            yield return Motion.Run(Seconds, t =>
            {
                apart.SetFloat(Moment, t);
                together.SetFloat(Moment, t);
                step(t);
                if (t > 0.92f || Time.time < nextKnock) return;
                nextKnock = Time.time + 0.13f;
                sound.Build();
                var at = new Vector3(UnityEngine.Random.Range(box.min.x, box.max.x), Mathf.Lerp(box.min.y, box.max.y, t), box.max.z);
                effects.Dust(at, new Color(0.87f, 0.81f, 0.7f), 4, 0.8f);
            });
            ruined.sharedMaterial = before;
            restored.sharedMaterial = after;
            Destroy(apart);
            Destroy(together);
            Show(true);
        }
    }
}
