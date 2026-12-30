using System.Collections;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The team in the city: Marta waits where work is next, Theo walks about, and Rosa stands before her bakery once it is open.</summary>
    public sealed class CityPeople : MonoBehaviour
    {
        private const float Scale = 0.29f, Speed = 0.32f, Height = 0.03f;
        /// <summary>From a place to the pavement in front of it.</summary>
        private static readonly Vector3 Front = new Vector3(0.75f, 0f, 1.35f);

        private Cast cast;
        private CityPlace[] places;
        private City city;
        private Figure marta, theo, rosa;

        public void Initialise(Cast people, CityPlace[] all, City state, CityPlace fresh)
        {
            (cast, places, city) = (people, all, state);
            CityPlace next = fresh != null ? fresh : places.FirstOrDefault(p => city.IsOpen(p.Id)) ?? places[0];
            marta = Stand("Marta", next, 0f);
            theo = Stand("Theo", places.First(p => p.Id == "bakery"), -1.5f);
            if (city.IsRestored("bakery") && (fresh == null || fresh.Id != "bakery")) rosa = Stand("Rosa", places.First(p => p.Id == "bakery"), -0.75f);
            StartCoroutine(Wander());
        }

        private Figure Stand(string name, CityPlace place, float aside)
        {
            Figure figure = cast.Place(name, transform, Spot(place, aside), Scale);
            figure.Face(figure.transform.position + new Vector3(-0.35f, 0f, 1f), true);
            return figure;
        }

        private static Vector3 Spot(CityPlace place, float aside)
        {
            Vector3 at = place.transform.position + Front + Vector3.right * aside;
            at.y = Height;
            return at;
        }

        public void Celebrate(CityPlace done, CityPlace next)
        {
            if (rosa == null && done.Id == "bakery") rosa = Stand("Rosa", done, -0.75f);
            StartCoroutine(Rejoice(next));
        }

        private IEnumerator Rejoice(CityPlace next)
        {
            Figure[] all = GetComponentsInChildren<Figure>();
            foreach (Figure figure in all) figure.Gesture = Gesture.Cheer;
            yield return new WaitForSeconds(3f);
            foreach (Figure figure in all) figure.Gesture = Gesture.None;
            if (next == null) yield break;
            marta.transform.position = Spot(next, 0f);
            marta.Gesture = Gesture.Wave;
            yield return new WaitForSeconds(4f);
            marta.Gesture = Gesture.None;
        }

        /// <summary>Theo looks at one front of the street after another.</summary>
        private IEnumerator Wander()
        {
            Vector3 home = theo.transform.position;
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(3f, 6f));
                if (theo.Gesture != Gesture.None) continue;
                yield return theo.WalkTo(home + Vector3.right * Random.Range(-1.2f, 0.4f), Speed);
                theo.Face(theo.transform.position + (Random.value < 0.5f ? Vector3.back : new Vector3(-0.35f, 0f, 1f)));
            }
        }
    }
}
