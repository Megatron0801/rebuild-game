using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>What a demolition adds to the mission's interface: two swings, how many are left, the chosen row, and what must stay.</summary>
    public sealed class CraneHud : MonoBehaviour
    {
        private RectTransform page, swings;
        private Text left, right;
        private Action onLeft, onRight;
        private readonly RectTransform[] arrows = new RectTransform[2];
        private readonly List<(RectTransform sign, Vector3 spot)> keepers = new List<(RectTransform, Vector3)>();
        private Camera view;
        private Vector3[] ends;

        public void Initialise(RectTransform safe, Camera camera)
        {
            view = camera;
            page = Ui.Fill("Crane", safe);
            page.SetAsFirstSibling(); // Below the shared parts, so that messages stay readable.
            for (int i = 0; i < 2; i++)
            {
                Image arrow = Ui.Picture(page, "Arrow", Icons.Arrow, Ui.Cream, 64);
                arrow.rectTransform.localScale = new Vector3(i == 0 ? 1f : -1f, 1f, 1f);
                arrows[i] = arrow.rectTransform;
            }
            left = Ui.Button(page, "Left", "", new Vector2(0.5f, 0), new Vector2(-255, 120), new Vector2(470, 150), Ui.Leaf, () => onLeft?.Invoke());
            right = Ui.Button(page, "Right", "", new Vector2(0.5f, 0), new Vector2(255, 120), new Vector2(470, 150), Ui.Leaf, () => onRight?.Invoke());
            swings = Ui.Box("Swings", page, new Vector2(0.5f, 0), new Vector2(0, 262), new Vector2(620, 92));
            Ui.Face(swings, Ui.Night).raycastTarget = false;
        }

        public void Hide() => page.gameObject.SetActive(false);

        public void Show(Action fromLeft, Action fromRight)
        {
            page.gameObject.SetActive(true);
            (onLeft, onRight) = (fromLeft, fromRight);
            left.text = Texts.Get("button.left");
            right.text = Texts.Get("button.right");
        }

        /// <summary>One ball for every swing; the used ones are pale.</summary>
        public void ShowSwings(int remaining, int all)
        {
            foreach (Transform old in swings) Destroy(old.gameObject);
            for (int i = 0; i < all; i++)
            {
                Image ball = Ui.Picture(swings, "Ball", Icons.For(Core.WorkKind.Demolition), i < remaining ? Ui.Cream : new Color(1f, 1f, 1f, 0.2f), 56);
                ball.rectTransform.anchoredPosition = new Vector2((i - (all - 1) / 2f) * 70f, 0f);
            }
        }

        /// <summary>Marks the blocks that must survive.</summary>
        public void ShowKeepers(IEnumerable<Vector3> spots)
        {
            foreach ((RectTransform sign, Vector3 _) in keepers) Destroy(sign.gameObject);
            keepers.Clear();
            foreach (Vector3 spot in spots)
            {
                Image back = Ui.Picture(page, "Keep", Icons.Disc, Ui.Leaf, 66);
                back.rectTransform.SetAsFirstSibling();
                Ui.Picture(back.transform, "Shield", Icons.Shield, Color.white, 42);
                keepers.Add((back.rectTransform, spot));
            }
        }

        /// <param name="row">The two ends of the chosen row, left one first; null hides the arrows.</param>
        public void MarkRow(params Vector3[] row) => ends = row;

        private void LateUpdate()
        {
            float beat = GameSettings.ReducedMotion ? 0f : 8f * Mathf.Sin(Time.time * 5f);
            for (int i = 0; i < 2; i++)
            {
                arrows[i].gameObject.SetActive(ends != null);
                if (ends != null) arrows[i].position = (Vector2)view.WorldToScreenPoint(ends[i]) + new Vector2((i == 0 ? -1f : 1f) * (34f + beat) * page.lossyScale.x, 0f);
            }
            foreach ((RectTransform sign, Vector3 spot) in keepers) sign.position = (Vector2)view.WorldToScreenPoint(spot);
        }
    }
}
