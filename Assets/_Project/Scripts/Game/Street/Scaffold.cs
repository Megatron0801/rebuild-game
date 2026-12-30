using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Poles, planks and a tarpaulin around a building that waits for the rest of its material.</summary>
    public sealed class Scaffold : MonoBehaviour
    {
        private const float Front = 3.75f, Side = -4.35f, Lift = 1.9f;

        private Material pole, plank, cloth;

        /// <param name="line">The height up to which the building is repaired.</param>
        public static Scaffold Create(Transform parent, Bounds building, float line, Shader lit)
        {
            var scaffold = new GameObject("Scaffold").AddComponent<Scaffold>();
            scaffold.transform.SetParent(parent, false);
            scaffold.Build(lit, building, Mathf.Clamp(line + 1.1f, 2.6f, building.max.y));
            return scaffold;
        }

        private void Build(Shader lit, Bounds building, float top)
        {
            Material Paint(int colour)
            {
                var paint = new Material(lit) { color = Props.Hex(colour) };
                paint.SetFloat("_Smoothness", 0.15f);
                return paint;
            }
            pole = Paint(0x8E9698);
            plank = Paint(0xB98A55);
            cloth = Paint(0x3E7FA8);
            float left = Side, right = 3.9f, ground = -0.05f;
            int bays = 4;
            for (int i = 0; i <= bays; i++)
            {
                float x = Mathf.Lerp(left, right, i / (float)bays);
                foreach (float z in new[] { Front, Front + 0.8f }) Bar(pole, new Vector3(x, ground, z), new Vector3(x, top + 0.5f, z), 0.07f);
            }
            foreach (float z in new[] { 1.2f, -1.4f })
                foreach (float x in new[] { left, left - 0.8f }) Bar(pole, new Vector3(x, ground, z), new Vector3(x, top + 0.5f, z), 0.07f);
            for (float y = Lift; y < top + 0.3f; y += Lift)
            {
                Box(plank, new Vector3((left + right) / 2f, y, Front + 0.4f), new Vector3(right - left + 0.3f, 0.07f, 0.72f), Quaternion.identity);
                Box(plank, new Vector3(left - 0.4f, y, 1.1f), new Vector3(0.72f, 0.07f, 5.4f), Quaternion.identity);
                Bar(pole, new Vector3(left, y + 0.85f, Front + 0.8f), new Vector3(right, y + 0.85f, Front + 0.8f), 0.05f);
                float x = Mathf.Lerp(left, right, 0.25f * (1 + Mathf.RoundToInt(y / Lift) % 3));
                Bar(pole, new Vector3(x, y - Lift, Front + 0.8f), new Vector3(x + 2f, y, Front + 0.8f), 0.05f);
            }
            // The tarpaulin hangs over the open upper floor.
            Box(cloth, new Vector3(-0.2f, Mathf.Min(top + 1.5f, building.max.y + 0.1f), 0.9f), new Vector3(5.2f, 0.05f, 4.4f), Quaternion.Euler(22f, 0f, -3f));
        }

        private void Bar(Material paint, Vector3 from, Vector3 to, float thickness) =>
            Box(paint, (from + to) / 2f, new Vector3(thickness, (to - from).magnitude, thickness), Quaternion.FromToRotation(Vector3.up, to - from));

        private void Box(Material paint, Vector3 at, Vector3 size, Quaternion turn)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(transform, false);
            box.transform.SetPositionAndRotation(at, turn);
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = paint;
        }

        private void OnDestroy()
        {
            Destroy(pole);
            Destroy(plank);
            Destroy(cloth);
        }
    }
}
