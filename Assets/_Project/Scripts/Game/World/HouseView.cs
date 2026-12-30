using System.Collections;
using System.Collections.Generic;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The house in each of its stages. Every stage is a different model, not a recolour.</summary>
    public sealed class HouseView : MonoBehaviour
    {
        private Props props;
        private Transform model;

        public static HouseView Create(Props props, Transform parent, Vector3 position)
        {
            var root = new GameObject("House");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            var view = root.AddComponent<HouseView>();
            view.props = props;
            return view;
        }

        public void Show(BuildingStage stage)
        {
            if (model != null) Destroy(model.gameObject);
            model = new GameObject("Model " + stage).transform;
            model.SetParent(transform, false);
            if (stage == BuildingStage.Ruined) Ruin();
            else Restored(stage);
        }

        /// <summary>Raises the scaffold, swaps the model behind dust, then lets the new parts pop in from the ground up.</summary>
        public IEnumerator Rebuild(BuildingStage stage, Effects effects, Sound sound)
        {
            Transform scaffold = Scaffold();
            for (int hit = 0; hit < 5; hit++)
            {
                sound.Build();
                Haptics.Light();
                effects.Dust(transform.position + new Vector3(Random.Range(-1.8f, 1.8f), 0.4f, -1.3f), Props.Hex(0xC9B79C), 9);
                yield return new WaitForSeconds(0.2f);
            }
            Show(stage);
            var parts = new List<Transform>();
            foreach (Transform part in model) parts.Add(part);
            parts.Sort((a, b) => a.localPosition.y.CompareTo(b.localPosition.y));
            foreach (Transform part in parts) part.localScale = Vector3.one * 0.001f;
            float gap = 0.9f / parts.Count;
            foreach (Transform part in parts)
            {
                StartCoroutine(Motion.Pop(part, Vector3.one, 0.35f));
                yield return new WaitForSeconds(gap);
            }
            yield return new WaitForSeconds(0.35f);
            yield return Motion.Run(0.35f, t => scaffold.localScale = new Vector3(1f, Mathf.Max(0.001f, 1f - t), 1f));
            Destroy(scaffold.gameObject);
        }

        private Transform Scaffold()
        {
            var scaffold = new GameObject("Scaffold").transform;
            scaffold.SetParent(transform, false);
            Color pole = Props.Hex(0xD9A441), deck = Props.Hex(0x9C6B3E);
            for (int x = -1; x <= 1; x++)
                props.Box(scaffold, "Pole", new Vector3(0.09f, 3f, 0.09f), pole, new Vector3(x * 2.2f, 1.5f, -1.9f), default, 0.01f);
            for (int level = 1; level <= 2; level++)
                props.Box(scaffold, "Deck", new Vector3(4.7f, 0.08f, 0.5f), deck, new Vector3(0, level * 1.2f, -1.9f), default, 0.01f);
            StartCoroutine(Motion.Pop(scaffold, Vector3.one, 0.4f));
            return scaffold;
        }

        private void Ruin()
        {
            Color wall = Props.Hex(0x9B9084), dark = Props.Hex(0x5C534B), wood = Props.Hex(0x75604B);
            props.Box(model, "Slab", new Vector3(4.4f, 0.2f, 3.2f), Props.Hex(0x857D74), new Vector3(0, 0.1f, 0));
            props.Part(model, "BackWall", MeshBuilder.Box(new Vector3(4f, 1.9f, 0.22f), 0.03f, 0.05f, 3), props.Opaque(wall * 0.9f), new Vector3(0, 1.1f, 1.3f));
            props.Part(model, "LeftWall", MeshBuilder.Box(new Vector3(0.22f, 1.5f, 2.6f), 0.03f, 0.06f, 5), props.Opaque(wall), new Vector3(-1.9f, 0.9f, 0));
            props.Part(model, "RightWall", MeshBuilder.Box(new Vector3(0.22f, 0.8f, 2.2f), 0.03f, 0.08f, 8), props.Opaque(wall), new Vector3(1.9f, 0.55f, 0.2f));
            props.Part(model, "FrontLeft", MeshBuilder.Box(new Vector3(1.3f, 1.4f, 0.22f), 0.03f, 0.07f, 11), props.Opaque(wall * 1.05f), new Vector3(-1.3f, 0.85f, -1.3f));
            props.Part(model, "FrontRight", MeshBuilder.Box(new Vector3(0.9f, 0.6f, 0.22f), 0.03f, 0.1f, 13), props.Opaque(wall * 1.05f), new Vector3(1.4f, 0.45f, -1.3f));
            props.Box(model, "Window", new Vector3(0.6f, 0.6f, 0.05f), dark, new Vector3(-1.3f, 0.95f, -1.43f), default, 0.01f);
            props.Box(model, "Board", new Vector3(0.85f, 0.14f, 0.05f), wood, new Vector3(-1.3f, 1.0f, -1.48f), new Vector3(0, 0, 18), 0.01f);
            props.Box(model, "Board", new Vector3(0.85f, 0.14f, 0.05f), wood, new Vector3(-1.3f, 0.85f, -1.49f), new Vector3(0, 0, -12), 0.01f);
            props.Box(model, "RoofPiece", new Vector3(2.4f, 0.12f, 1.9f), Props.Hex(0x7D5348), new Vector3(-0.8f, 1.85f, 0.5f), new Vector3(24, 0, -14));
            props.Box(model, "Rafter", new Vector3(3.4f, 0.13f, 0.13f), wood, new Vector3(0.6f, 1.4f, 0.1f), new Vector3(0, 25, -26), 0.02f);
            props.Box(model, "Rafter", new Vector3(2.8f, 0.13f, 0.13f), wood, new Vector3(0.7f, 1.2f, 0.8f), new Vector3(0, -12, -30), 0.02f);
            for (int i = 0; i < 6; i++)
                props.Part(model, "Weed", MeshBuilder.Cylinder(0.12f, 0f, 0.35f + i % 3 * 0.1f, 4), props.Opaque(Props.Hex(0x8C8A4E)), new Vector3(-2.3f + i * 0.93f, 0, -1.75f - i % 2 * 0.2f));
        }

        private void Restored(BuildingStage stage)
        {
            bool active = stage >= BuildingStage.Active, modern = stage >= BuildingStage.Modernized;
            Color wall = modern ? Props.Hex(0xF7F1E3) : Props.Hex(0xEBD7B0);
            Color roof = modern ? Props.Hex(0x3F5B70) : Props.Hex(0xC4583C);
            Color trim = Props.Hex(0xFFFFFF), door = modern ? Props.Hex(0x2F7F79) : Props.Hex(0x8A5230);
            float wallHeight = 1.9f;

            props.Box(model, "Slab", new Vector3(4.4f, 0.2f, 3.2f), Props.Hex(0xC8BFB0), new Vector3(0, 0.1f, 0));
            props.Box(model, "Walls", new Vector3(4f, wallHeight, 2.8f), wall, new Vector3(0, 0.2f + wallHeight / 2, 0));
            props.Box(model, "Door", new Vector3(0.75f, 1.35f, 0.1f), door, new Vector3(0, 0.87f, -1.43f));
            props.Part(model, "Knob", MeshBuilder.Ball(0.05f), props.Opaque(Props.Hex(0xE8C15A)), new Vector3(0.25f, 0.85f, -1.52f));
            props.Box(model, "Step", new Vector3(1.1f, 0.12f, 0.5f), Props.Hex(0xB5AB9B), new Vector3(0, 0.06f, -1.8f));
            Window(new Vector3(-1.3f, 1.2f, -1.43f), 0, active);
            Window(new Vector3(1.3f, 1.2f, -1.43f), 0, active);
            Window(new Vector3(2.03f, 1.2f, 0.2f), -90, active);

            if (!modern)
            {
                props.Part(model, "Roof", MeshBuilder.Roof(4.7f, 1.35f, 3.6f), props.Opaque(roof), new Vector3(0, 2.1f, 0));
                props.Box(model, "Ridge", new Vector3(4.8f, 0.12f, 0.2f), roof * 0.85f, new Vector3(0, 3.45f, 0));
            }
            else
            {
                props.Box(model, "UpperFloor", new Vector3(2.7f, 1.5f, 2.5f), Props.Hex(0xD98E5F), new Vector3(-0.6f, 2.85f, 0.1f));
                props.Part(model, "Roof", MeshBuilder.Roof(3.2f, 0.95f, 3.1f), props.Opaque(roof), new Vector3(-0.6f, 3.6f, 0.1f));
                props.Box(model, "Terrace", new Vector3(1.4f, 0.1f, 2.8f), Props.Hex(0xA9774A), new Vector3(1.35f, 2.13f, 0));
                props.Box(model, "Rail", new Vector3(1.4f, 0.08f, 0.06f), trim, new Vector3(1.35f, 2.6f, -1.35f), default, 0.01f);
                for (int i = 0; i < 4; i++)
                    props.Box(model, "RailPost", new Vector3(0.05f, 0.45f, 0.05f), trim, new Vector3(0.75f + i * 0.4f, 2.38f, -1.35f), default, 0.01f);
                Window(new Vector3(-1.1f, 2.9f, -1.18f), 0, true);
                Window(new Vector3(-0.1f, 2.9f, -1.18f), 0, true);
                for (int i = 0; i < 2; i++)
                    props.Box(model, "SolarPanel", new Vector3(1.05f, 0.05f, 0.9f), Props.Hex(0x203B66), new Vector3(-1.2f + i * 1.2f, 4.15f, -0.72f), new Vector3(-31.5f, 0, 0), 0.01f);
                props.Box(model, "Awning", new Vector3(1.4f, 0.08f, 0.8f), Props.Hex(0x2F7F79), new Vector3(0, 1.72f, -1.75f), new Vector3(-14, 0, 0));
            }

            if (!active) return;
            float chimneyTop = modern ? 4.3f : 3.3f;
            props.Box(model, "Chimney", new Vector3(0.4f, 1.1f, 0.4f), Props.Hex(0xA35A45), new Vector3(modern ? -1.6f : -1.3f, chimneyTop - 0.2f, 0.7f));
            for (int i = 0; i < 8; i++)
            {
                if (i == 3 || i == 4) continue;
                float x = -2.6f + i * 0.743f;
                props.Box(model, "FencePost", new Vector3(0.12f, 0.6f, 0.07f), trim, new Vector3(x, 0.3f, -2.4f), default, 0.02f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                props.Box(model, "FenceRail", new Vector3(1.75f, 0.08f, 0.05f), trim, new Vector3(side * 1.85f, 0.4f, -2.36f), default, 0.01f);
                for (int i = 0; i < 4; i++)
                {
                    Color petal = i % 2 == 0 ? Props.Hex(0xF2679A) : Props.Hex(0xF7C948);
                    var spot = new Vector3(side * (0.85f + i * 0.4f), 0, -1.75f);
                    props.Part(model, "Bush", MeshBuilder.Ball(0.18f, 0.1f, i), props.Opaque(Props.Hex(0x5FA94C)), spot + Vector3.up * 0.14f);
                    props.Part(model, "Flower", MeshBuilder.Ball(0.09f), props.Opaque(petal), spot + Vector3.up * 0.35f);
                }
            }
        }

        private void Window(Vector3 position, float yaw, bool lit)
        {
            var window = new GameObject("Window").transform;
            window.SetParent(model, false);
            window.localPosition = position;
            window.localEulerAngles = new Vector3(0, yaw, 0);
            props.Box(window, "Frame", new Vector3(0.8f, 0.8f, 0.08f), Color.white, Vector3.zero, default, 0.02f);
            Material pane = lit ? props.Glowing(Props.Hex(0xFFD27A)) : props.Opaque(Props.Hex(0x7FA6B8));
            props.Part(window, "Pane", MeshBuilder.Box(new Vector3(0.64f, 0.64f, 0.08f), 0.01f), pane, new Vector3(0, 0, -0.02f));
            props.Box(window, "Bar", new Vector3(0.05f, 0.64f, 0.05f), Color.white, new Vector3(0, 0, -0.05f), default, 0.005f);
            props.Box(window, "Bar", new Vector3(0.64f, 0.05f, 0.05f), Color.white, new Vector3(0, 0, -0.05f), default, 0.005f);
        }
    }
}
