using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Two shared particle systems with a hard cap, so effects never pile up on weak phones.</summary>
    public sealed class Effects : MonoBehaviour
    {
        private ParticleSystem dust, confetti;

        public void Initialise(ArtLibrary art)
        {
            dust = Create("Dust", art.particle, 150, -0.05f, 0.9f);
            confetti = Create("Confetti", art.particle, 150, 0.9f, 1.8f);
        }

        public void Dust(Vector3 position, Color color, int count, float size = 1f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 around = Random.insideUnitCircle;
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = position + new Vector3(around.x, Random.value * 0.3f, around.y) * 0.4f,
                    velocity = new Vector3(around.x * 1.6f, Random.Range(0.3f, 1.4f), around.y * 1.6f),
                    startColor = Color.Lerp(color, Color.white, Random.Range(0.2f, 0.55f)),
                    startSize = Random.Range(0.18f, 0.45f) * size
                }, 1);
            }
        }

        public void Confetti(Vector3 position, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 around = Random.insideUnitCircle;
                confetti.Emit(new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = new Vector3(around.x * 4f, Random.Range(4f, 8f), around.y * 4f),
                    startColor = Color.HSVToRGB(Random.value, 0.6f, 1f),
                    startSize = Random.Range(0.1f, 0.2f)
                }, 1);
            }
        }

        private ParticleSystem Create(string name, Material material, int max, float gravity, float life)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            system.Stop();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = max;
            main.startLifetime = life;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.2f, 1f), new Keyframe(1, 0f)));
            holder.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return system;
        }
    }
}
