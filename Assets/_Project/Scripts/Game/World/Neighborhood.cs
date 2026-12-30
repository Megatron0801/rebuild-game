using System.Collections;
using System.Collections.Generic;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// Ground, road, neighbours, plants, people and light. Life runs from 0 (abandoned) to 1
    /// (fully restored) and changes all of them together.
    /// </summary>
    public sealed class Neighborhood : MonoBehaviour
    {
        private Props props;
        private Light sun;
        private Camera view;
        private Material grass, lot;
        private readonly List<GameObject> dead = new List<GameObject>();
        private readonly List<(GameObject item, float from)> living = new List<(GameObject, float)>();
        private readonly List<Material> neighbourWalls = new List<Material>();
        private readonly List<Walker> walkers = new List<Walker>();
        private float life;

        private sealed class Walker
        {
            public Transform Body;
            public float From, Speed, Start, Lane;
        }

        public static readonly Vector3 HousePosition = new Vector3(0, 0, 3.6f);
        public static readonly Vector3 RecyclerPosition = new Vector3(4.7f, 0, 2.6f);

        public void Initialise(Props source, Light light, Camera camera)
        {
            props = source;
            sun = light;
            view = camera;
            grass = new Material(props.Art.opaque);
            lot = new Material(props.Art.opaque);
            props.Part(transform, "Grass", MeshBuilder.Box(new Vector3(60, 0.4f, 60), 0), grass, new Vector3(0, -0.24f, 0));
            GameObject yard = props.Part(transform, "Lot", MeshBuilder.Box(new Vector3(8.2f, 0.1f, 8f), 0.03f), lot, new Vector3(0, -0.04f, 0.9f));
            yard.AddComponent<BoxCollider>().size = new Vector3(60, 0.1f, 60);

            props.Box(transform, "Road", new Vector3(60, 0.06f, 3.2f), Props.Hex(0x5B5F66), new Vector3(0, -0.02f, -7.4f));
            props.Box(transform, "Pavement", new Vector3(60, 0.12f, 0.9f), Props.Hex(0xA9A59C), new Vector3(0, 0, -5.4f));
            for (int i = -8; i <= 8; i++)
                props.Box(transform, "RoadLine", new Vector3(1.2f, 0.02f, 0.12f), Props.Hex(0xE6E2D6), new Vector3(i * 2.6f, 0.02f, -7.4f), default, 0.005f);

            NeighbourHouse(new Vector3(-9f, 0, 4.2f), Props.Hex(0xE3B08C), 1);
            NeighbourHouse(new Vector3(9.6f, 0, 4.6f), Props.Hex(0xA9C6D9), 2);
            NeighbourHouse(new Vector3(-4.5f, 0, 11f), Props.Hex(0xEAD9A0), 3);
            NeighbourHouse(new Vector3(4.5f, 0, 11.5f), Props.Hex(0xC9D8A8), 4);

            var spots = new[]
            {
                new Vector3(-5.2f, 0, 5.6f), new Vector3(5.4f, 0, 6.4f), new Vector3(-5.6f, 0, 0.6f), new Vector3(0.2f, 0, 8.2f),
                new Vector3(6.6f, 0, -1.4f), new Vector3(-6.8f, 0, -3.2f), new Vector3(-9.5f, 0, 8.6f), new Vector3(9.4f, 0, 9.2f)
            };
            for (int i = 0; i < spots.Length; i++)
            {
                float height = 2.1f + i % 3 * 0.35f;
                dead.Add(props.DeadTree(transform, spots[i], height));
                Color leaves = Color.Lerp(Props.Hex(0x5FA94C), Props.Hex(0x9CC152), i % 4 / 3f);
                living.Add((props.Tree(transform, spots[i], height, leaves, i * 7), 0.2f + i * 0.09f));
            }
            for (int i = 0; i < 3; i++)
            {
                var lamp = new GameObject("Lamp");
                lamp.transform.SetParent(transform, false);
                lamp.transform.localPosition = new Vector3(-5.5f + i * 5.5f, 0, -5.6f);
                props.Part(lamp.transform, "Pole", MeshBuilder.Cylinder(0.06f, 0.05f, 2.2f, 6), props.Opaque(Props.Hex(0x34444F)), Vector3.zero);
                props.Part(lamp.transform, "Light", MeshBuilder.Ball(0.18f), props.Glowing(Props.Hex(0xFFE2A0)), new Vector3(0, 2.3f, 0));
                living.Add((lamp, 0.5f));
            }
            for (int i = 0; i < 5; i++) walkers.Add(Person(i));
            SetLife(0f);
        }

        public void SetLife(float value)
        {
            life = value;
            grass.color = Color.Lerp(Props.Hex(0x968A6C), Props.Hex(0x86B85A), life);
            lot.color = Color.Lerp(Props.Hex(0x8A7B66), Props.Hex(0xA9C878), life);
            sun.color = Color.Lerp(Props.Hex(0xD9D3C8), Props.Hex(0xFFE9C4), life);
            sun.intensity = Mathf.Lerp(0.95f, 1.45f, life);
            RenderSettings.ambientLight = Color.Lerp(Props.Hex(0x7F8288), Props.Hex(0x9FB4C4), life);
            Color sky = Color.Lerp(Props.Hex(0xA7A59E), Props.Hex(0x9FD3E8), life);
            view.backgroundColor = sky;
            RenderSettings.fogColor = sky;
            for (int i = 0; i < neighbourWalls.Count; i++)
                neighbourWalls[i].color = Color.Lerp(Props.Hex(0x8F8A83), neighbourColors[i], life);
            for (int i = 0; i < living.Count; i++)
            {
                float size = Mathf.Clamp01((life - living[i].from) * 5f);
                living[i].item.SetActive(size > 0f);
                living[i].item.transform.localScale = Vector3.one * Mathf.Max(0.001f, Motion.Back(size));
                if (i < dead.Count) dead[i].SetActive(size <= 0f);
            }
            foreach (Walker walker in walkers) walker.Body.gameObject.SetActive(life >= walker.From);
        }

        public IEnumerator Grow(float to, float seconds)
        {
            float from = life;
            yield return Motion.Run(seconds, t => SetLife(Mathf.Lerp(from, to, Motion.Smooth(t))));
        }

        private readonly List<Color> neighbourColors = new List<Color>();

        private void NeighbourHouse(Vector3 position, Color color, int seed)
        {
            var root = new GameObject("Neighbour").transform;
            root.SetParent(transform, false);
            root.localPosition = position;
            var wall = new Material(props.Art.opaque);
            var roof = new Material(props.Art.opaque);
            neighbourWalls.Add(wall);
            neighbourColors.Add(color);
            neighbourWalls.Add(roof);
            neighbourColors.Add(Color.Lerp(Props.Hex(0xB4553F), Props.Hex(0x5B6E80), seed % 2));
            float height = 1.8f + seed % 3 * 0.3f;
            props.Part(root, "Walls", MeshBuilder.Box(new Vector3(3.4f, height, 2.6f), 0.05f), wall, new Vector3(0, height / 2, 0));
            props.Part(root, "Roof", MeshBuilder.Roof(4f, 1.2f, 3.2f), roof, new Vector3(0, height, 0));
            props.Box(root, "Door", new Vector3(0.65f, 1.2f, 0.08f), Props.Hex(0x5E4634), new Vector3(0, 0.6f, -1.33f));
            props.Box(root, "Window", new Vector3(0.6f, 0.6f, 0.08f), Props.Hex(0x56636B), new Vector3(1.1f, 1.1f, -1.33f));
            props.Box(root, "Window", new Vector3(0.6f, 0.6f, 0.08f), Props.Hex(0x56636B), new Vector3(-1.1f, 1.1f, -1.33f));
        }

        private Walker Person(int index)
        {
            var clothes = new[] { 0xE0704F, 0x4F8FC0, 0xE3B23C, 0x7B62A8, 0x4FA37E };
            var body = new GameObject("Person").transform;
            body.SetParent(transform, false);
            props.Part(body, "Body", MeshBuilder.Cylinder(0.2f, 0.13f, 0.62f, 8), props.Opaque(Props.Hex(clothes[index])), Vector3.zero);
            props.Part(body, "Head", MeshBuilder.Ball(0.15f), props.Opaque(Props.Hex(index % 2 == 0 ? 0xE9BE98 : 0xA9714B)), new Vector3(0, 0.76f, 0));
            return new Walker
            {
                Body = body,
                From = 0.3f + index * 0.14f,
                Speed = (index % 2 == 0 ? 1f : -1f) * (0.8f + index * 0.08f),
                Start = index * 5.3f,
                Lane = -5.2f - index % 2 * 0.4f
            };
        }

        private void Update()
        {
            foreach (Walker walker in walkers)
            {
                if (!walker.Body.gameObject.activeSelf) continue;
                float x = Mathf.Repeat(walker.Start + Time.time * walker.Speed, 24f) - 12f;
                float bob = Mathf.Abs(Mathf.Sin(Time.time * 7f + walker.Start)) * 0.06f;
                walker.Body.localPosition = new Vector3(x, 0.06f + bob, walker.Lane);
            }
        }
    }
}
