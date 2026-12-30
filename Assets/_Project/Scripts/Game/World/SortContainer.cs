using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>An open container for one material, marked with both a colour and a shape.</summary>
    public sealed class SortContainer : MonoBehaviour
    {
        private const float CatchRadius = 1.05f;

        private Transform model;
        private MeshRenderer skin;
        private Material[] plain, lit;
        private Material shine;
        private float glow;

        public MaterialKind Kind { get; private set; }
        public Vector3 Mouth => transform.position + Vector3.up * 0.45f;

        /// <summary>Set each frame while a piece hovers above.</summary>
        public bool Hovered { get; set; }

        public static SortContainer Create(Props props, Transform parent, MaterialKind kind, Vector3 position)
        {
            var root = new GameObject("Container " + kind);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            var container = root.AddComponent<SortContainer>();
            container.Kind = kind;
            container.model = new GameObject("Model").transform;
            container.model.SetParent(root.transform, false);
            Color color = Props.ColorOf(kind);
            Transform m = container.model;
            const float w = 1.45f, h = 0.8f, d = 1.2f;
            props.Box(m, "Floor", new Vector3(w, 0.1f, d), color * 0.55f, new Vector3(0, 0.05f, 0));
            props.Box(m, "Front", new Vector3(w, h, 0.1f), color, new Vector3(0, h / 2, -d / 2));
            props.Box(m, "Back", new Vector3(w, h, 0.1f), color * 0.85f, new Vector3(0, h / 2, d / 2));
            props.Box(m, "Left", new Vector3(0.1f, h, d), color * 0.8f, new Vector3(-w / 2, h / 2, 0));
            props.Box(m, "Right", new Vector3(0.1f, h, d), color * 0.8f, new Vector3(w / 2, h / 2, 0));

            var sign = new GameObject("Sign", typeof(SpriteRenderer));
            sign.transform.SetParent(m, false);
            sign.transform.localPosition = new Vector3(0, h * 0.5f, -d / 2 - 0.07f);
            sign.transform.localScale = Vector3.one * 0.5f;
            sign.GetComponent<SpriteRenderer>().sprite = Icons.For(kind);
            return container;
        }

        /// <summary>A container that uses a finished model standing on its base.</summary>
        public static SortContainer Create(GameObject prefab, Material rim, Transform parent, MaterialKind kind, Vector3 position)
        {
            var root = new GameObject("Container " + kind);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            var container = root.AddComponent<SortContainer>();
            container.Kind = kind;
            container.model = Instantiate(prefab, root.transform).transform;
            container.skin = container.model.GetComponentInChildren<MeshRenderer>();
            container.plain = container.skin.sharedMaterials;
            container.shine = new Material(rim);
            container.shine.SetColor("_Colour", Color.Lerp(Props.ColorOf(kind), Color.white, 0.15f) * 0.8f);
            container.shine.SetFloat("_Power", 1.7f);
            container.lit = new[] { container.plain[0], container.shine };
            return container;
        }

        /// <summary>The space the model fills at rest.</summary>
        public Bounds Box => new Bounds(transform.position + Vector3.up * 0.38f, new Vector3(1.49f, 0.77f, 1.22f));

        public bool Catches(Vector3 point)
        {
            Vector3 offset = point - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= CatchRadius * CatchRadius;
        }

        public void Bounce()
        {
            StopAllCoroutines();
            StartCoroutine(Motion.Run(0.3f, t =>
            {
                float squash = Mathf.Sin(t * Mathf.PI * 2f) * 0.12f * (1f - t);
                model.localScale = new Vector3(1f + squash, 1f - squash, 1f + squash);
            }));
        }

        private void OnDestroy()
        {
            if (shine != null) Destroy(shine);
        }

        private void LateUpdate()
        {
            if (skin != null && Hovered != skin.sharedMaterials.Length > 1) skin.sharedMaterials = Hovered ? lit : plain;
            glow = Mathf.MoveTowards(glow, Hovered ? 1f : 0f, Time.deltaTime * 8f);
            model.localPosition = Vector3.up * (glow * 0.12f);
            Hovered = false;
        }
    }
}
