using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Rebuild.EditorTools
{
    /// <summary>The team's truck: a body, two axles that turn, and two headlights.</summary>
    internal static class TruckBuilder
    {
        private const string Folder = "Assets/_Project/Art/Machines";

        internal static (Transform truck, Transform[] axles, Light[] lamps) Create(float scale)
        {
            Dictionary<string, MeshFilter> parts = StreetBuilder.Load<GameObject>($"{Folder}/Machines.fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(m => m.sharedMesh.name);
            var material = StreetBuilder.Load<Material>($"{Folder}/Machines.mat");
            Transform truck = new GameObject("Truck").transform;
            Transform Show(string name)
            {
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                part.SetParent(truck, false);
                part.localPosition = parts[name].transform.position;
                part.GetComponent<MeshFilter>().sharedMesh = parts[name].sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterial = material;
                return part;
            }
            Show("Truck_Body");
            Transform[] axles = { Show("Truck_WheelsFront"), Show("Truck_WheelsBack") };
            float front = parts["Truck_Body"].transform.position.z + parts["Truck_Body"].sharedMesh.bounds.max.z;
            Light[] lamps = new[] { -0.62f, 0.62f }.Select(x =>
            {
                var lamp = new GameObject("Headlight").AddComponent<Light>();
                lamp.transform.SetParent(truck, false);
                lamp.transform.localPosition = new Vector3(x, 0.85f, front + 0.05f);
                lamp.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                lamp.type = LightType.Spot;
                lamp.spotAngle = 62f;
                lamp.innerSpotAngle = 20f;
                lamp.color = LookDevBuilder.Hex(0xFFE3A6);
                lamp.range = 13f * scale;
                lamp.intensity = 30f * scale * scale;
                lamp.shadows = LightShadows.None;
                return lamp;
            }).ToArray();
            truck.localScale = Vector3.one * scale;
            return (truck, axles, lamps);
        }
    }
}
