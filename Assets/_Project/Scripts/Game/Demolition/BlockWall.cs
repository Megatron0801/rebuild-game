using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// The unsafe building, block by block. The rules say what breaks and what falls; this shows it with
    /// real falling bodies, dust and rubble. Nothing that happens here can change the outcome.
    /// </summary>
    public sealed class BlockWall : MonoBehaviour
    {
        public const float BlockWidth = 1.6f, BlockHeight = 1.4f, BlockDepth = 3f;
        /// <summary>How far behind the front the ball meets the wall.</summary>
        public const float StrikeDepth = 0.75f;
        private const int MostRubble = 46;
        private static readonly Color Dust = Props.Hex(0xC9BDA8);

        private BlockModels models;
        private Effects effects;
        private Sound sound;
        private StreetCamera shaken;
        private GameObject[,] blocks;
        private DemolitionPlan plan;
        private Transform rubble;

        public void Initialise(BlockModels library, Effects dust, Sound noise, StreetCamera view)
        {
            (models, effects, sound, shaken) = (library, dust, noise, view);
            rubble = new GameObject("Rubble").transform;
            rubble.SetParent(transform, false);
        }

        public float Width => plan.Width * BlockWidth;

        /// <summary>The middle of a block's front. Column 0 is the left one on the screen, which looks at the front.</summary>
        public Vector3 At(int x, int y) => transform.TransformPoint(new Vector3(((plan.Width - 1) / 2f - x) * BlockWidth, (y + 0.5f) * BlockHeight, 0f));

        public GameObject Block(int x, int y) => blocks[x, y];

        public void Build(DemolitionSession session)
        {
            if (blocks != null) foreach (GameObject old in blocks) if (old != null) Destroy(old);
            foreach (Transform piece in rubble) Destroy(piece.gameObject);
            plan = session.Plan;
            blocks = new GameObject[plan.Width, plan.Height];
            bool door = false;
            for (int x = 0; x < plan.Width; x++)
            {
                int top = -1;
                for (int y = 0; y < plan.Height; y++)
                {
                    BlockKind kind = session[x, y];
                    if (kind == BlockKind.Empty) continue;
                    top = y;
                    bool entrance = !door && y == 0 && kind == BlockKind.Weak;
                    door |= entrance;
                    Place(x, y, entrance ? models.door : models.For(kind, session.IsCracked(x, y), x + 2 * y));
                }
                if (top < 0) continue;
                var roof = new GameObject("Roof", typeof(MeshFilter), typeof(MeshRenderer));
                roof.transform.SetParent(blocks[x, top].transform, false);
                roof.GetComponent<MeshFilter>().sharedMesh = models.roofs[(x * 2 + 1) % models.roofs.Length];
                roof.GetComponent<MeshRenderer>().sharedMaterial = models.material;
            }
        }

        private void Place(int x, int y, Mesh mesh)
        {
            var block = new GameObject($"Block {x} {y}", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
            block.transform.SetParent(transform, false);
            block.transform.position = At(x, y);
            block.GetComponent<MeshFilter>().sharedMesh = mesh;
            block.GetComponent<MeshRenderer>().sharedMaterial = models.material;
            // A little smaller than the block, so that a falling one slips past its standing neighbour.
            var box = block.GetComponent<BoxCollider>();
            box.size = new Vector3(1.45f, 1.3f, BlockDepth - 0.2f);
            box.center = Vector3.back * (BlockDepth / 2f);
            blocks[x, y] = block;
        }

        /// <summary>Shows what a swing did. Ends when the dust has settled.</summary>
        /// <param name="push">The direction of the blow.</param>
        public IEnumerator Show(SwingResult result, Vector3 at, Vector3 push)
        {
            Haptics.Strong();
            sound.Impact(MaterialKind.Concrete, 1f);
            shaken.Shake(result.Cracked || result.ProtectedLost && result.Broken.Count == 0 ? 0.12f : 0.2f);
            effects.Dust(at + Vector3.forward * (StrikeDepth + 0.2f), Dust, 16, 2.2f);
            if (result.Cracked) Crack(at);
            foreach ((int x, int y) in result.Broken) Burst(x, y, push * 5f);
            if (result.Fallen.Count == 0)
            {
                yield return new WaitForSeconds(0.5f);
                yield break;
            }
            // From the ground up, as if every storey pulled the next one down.
            yield return new WaitForSeconds(0.12f);
            foreach (var storey in result.Fallen.GroupBy(f => f.y).OrderBy(g => g.Key))
            {
                foreach ((int x, int y) in storey) Drop(x, y, push);
                sound.Build();
                yield return new WaitForSeconds(0.07f);
            }
            yield return new WaitForSeconds(1.5f);
        }

        private void Crack(Vector3 at)
        {
            GameObject hit = blocks.Cast<GameObject>().Where(b => b != null).OrderBy(b => (b.transform.position - at).sqrMagnitude).First();
            hit.GetComponent<MeshFilter>().sharedMesh = models.For(BlockKind.Strong, true, 0);
            StartCoroutine(Motion.Run(0.3f, t => hit.transform.localRotation = Quaternion.Euler(0f, 0f, 3f * Mathf.Sin(t * Mathf.PI * 3f) * (1f - t))));
        }

        private void Drop(int x, int y, Vector3 push)
        {
            GameObject block = blocks[x, y];
            blocks[x, y] = null;
            var body = block.AddComponent<Rigidbody>();
            body.mass = 40f;
            body.linearVelocity = push * Random.Range(0.1f, 0.7f) + Vector3.down * 0.5f;
            body.angularVelocity = new Vector3(Random.Range(-0.6f, 0.9f), 0f, -push.x * Random.Range(0.2f, 1.1f));
            StartCoroutine(FallAndBurst(block, body));
        }

        private IEnumerator FallAndBurst(GameObject block, Rigidbody body)
        {
            float floor = transform.position.y, until = Time.time + 1.3f, fastest = 0f;
            yield return new WaitForFixedUpdate();
            while (Time.time < until && block != null)
            {
                float speed = body.linearVelocity.magnitude;
                fastest = Mathf.Max(fastest, speed);
                // It breaks where it lands: near the ground, or stopped by what lies there already.
                if (body.position.y < floor + 0.75f || fastest > 2f && speed < fastest * 0.4f) break;
                yield return new WaitForFixedUpdate();
            }
            if (block == null) yield break;
            Scatter(block.transform.position, body.linearVelocity * 0.25f, 3);
            Destroy(block);
            sound.Impact(MaterialKind.Concrete, 0.55f);
            shaken.Shake(0.13f);
            Haptics.Light();
        }

        private void Burst(int x, int y, Vector3 speed)
        {
            Vector3 at = blocks[x, y].transform.position;
            Destroy(blocks[x, y]);
            blocks[x, y] = null;
            Scatter(at, speed, 5);
        }

        private void Scatter(Vector3 at, Vector3 speed, int pieces)
        {
            // Out through the front, where it can be seen.
            at.z = transform.position.z + 0.5f;
            effects.Dust(at, Dust, 12, 3f);
            for (int i = 0; i < pieces && rubble.childCount < MostRubble; i++)
            {
                GameObject piece = Instantiate(models.rubble[Random.Range(0, models.rubble.Length)], at + Random.insideUnitSphere * 0.45f, Random.rotation, rubble);
                var body = piece.AddComponent<Rigidbody>();
                body.mass = 3f;
                body.linearVelocity = speed * Random.Range(0.4f, 1.1f) + new Vector3(Random.Range(-1f, 1f), Random.Range(0.5f, 2.5f), Random.Range(-0.6f, 1.6f));
                body.angularVelocity = Random.insideUnitSphere * 6f;
            }
        }

        /// <summary>The rubble is carried off: it sinks away in dust.</summary>
        public IEnumerator Clear()
        {
            var pieces = new List<(Transform piece, Vector3 size)>();
            foreach (Transform piece in rubble)
            {
                Destroy(piece.GetComponent<Rigidbody>());
                pieces.Add((piece, piece.localScale));
            }
            yield return Motion.Run(0.9f, t =>
            {
                for (int i = 0; i < pieces.Count; i++)
                {
                    float s = Mathf.Clamp01(t * 2f - i / (float)pieces.Count);
                    pieces[i].piece.localScale = pieces[i].size * (1f - s);
                }
            });
            foreach ((Transform piece, Vector3 _) in pieces) Destroy(piece.gameObject);
        }
    }
}
