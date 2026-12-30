using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The recycling machine: drums turn, the body shakes and finished cubes pop out.</summary>
    public sealed class RecyclerView : MonoBehaviour
    {
        private Props props;
        private Effects effects;
        private Transform body;
        private Transform[] drums;

        public bool Running { get; set; }

        public static RecyclerView Create(Props props, Effects effects, Transform parent, Vector3 position)
        {
            var root = new GameObject("Recycler");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            var view = root.AddComponent<RecyclerView>();
            view.props = props;
            view.effects = effects;
            view.body = new GameObject("Body").transform;
            view.body.SetParent(root.transform, false);
            Transform b = view.body;
            Color main = Props.Hex(0x3FA66B), dark = Props.Hex(0x2C4A3E);
            props.Box(b, "Base", new Vector3(1.9f, 0.25f, 1.5f), dark, new Vector3(0, 0.12f, 0));
            props.Box(b, "Hull", new Vector3(1.6f, 1.1f, 1.2f), main, new Vector3(0, 0.8f, 0), default, 0.1f);
            props.Part(b, "Hopper", MeshBuilder.Cylinder(0.4f, 0.75f, 0.5f, 8), props.Opaque(dark), new Vector3(0, 1.35f, 0));
            props.Box(b, "Chute", new Vector3(0.6f, 0.12f, 0.8f), dark, new Vector3(0, 0.45f, -0.9f), new Vector3(-25, 0, 0));
            props.Part(b, "Lamp", MeshBuilder.Ball(0.1f), props.Glowing(Props.Hex(0xFFC861)), new Vector3(0.6f, 1.45f, -0.45f));
            view.drums = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var drum = new GameObject("Drum").transform;
                drum.SetParent(b, false);
                drum.localPosition = new Vector3(i == 0 ? -0.4f : 0.4f, 0.95f, -0.62f);
                props.Part(drum, "Gear", MeshBuilder.Cylinder(0.27f, 0.27f, 0.1f, 6), props.Opaque(Props.Hex(0xF2E3C2)), Vector3.zero, new Vector3(-90, 0, 0));
                props.Box(drum, "Bar", new Vector3(0.44f, 0.09f, 0.05f), dark, new Vector3(0, 0, -0.12f), default, 0.01f);
                view.drums[i] = drum;
            }
            return view;
        }

        public void Produce(MaterialKind kind)
        {
            GameObject cube = props.Box(transform, "Cube", Vector3.one * 0.34f, Props.ColorOf(kind), new Vector3(0, 0.6f, -1f), default, 0.05f);
            Vector3 from = cube.transform.localPosition;
            Vector3 to = new Vector3(Random.Range(-0.7f, 0.7f), 0.2f, -1.9f);
            effects.Dust(transform.TransformPoint(from), Props.ColorOf(kind), 5);
            StartCoroutine(Motion.Run(0.7f, t =>
            {
                float hop = Mathf.Clamp01(t * 1.6f);
                cube.transform.localPosition = Vector3.Lerp(from, to, hop) + Vector3.up * (Mathf.Sin(hop * Mathf.PI) * 0.8f);
                cube.transform.localEulerAngles = new Vector3(0, hop * 180f, 0);
                cube.transform.localScale = Vector3.one * (t < 0.75f ? 1f : Mathf.Max(0.001f, (1f - t) * 4f));
                if (t >= 1f) Destroy(cube);
            }));
        }

        private void Update()
        {
            if (Running)
            {
                drums[0].Rotate(0, 0, 420f * Time.deltaTime, Space.Self);
                drums[1].Rotate(0, 0, -420f * Time.deltaTime, Space.Self);
            }
            body.localPosition = Running
                ? new Vector3(Mathf.Sin(Time.time * 61f), Mathf.Abs(Mathf.Sin(Time.time * 47f)), 0) * 0.015f
                : Vector3.zero;
        }
    }
}
