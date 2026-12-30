using System;
using System.Linq;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The people of Green Valley: a model to put into a scene and a picture for what they say.</summary>
    public sealed class Cast : ScriptableObject
    {
        [Serializable]
        public struct Member
        {
            public string name;
            public Figure figure;
            public Texture2D portrait;
        }

        public Member[] members;

        public Member this[string name] => members.First(m => m.name == name);

        public Figure Place(string name, Transform parent, Vector3 at, float scale)
        {
            Figure figure = Instantiate(this[name].figure, at, Quaternion.identity, parent);
            figure.name = name;
            figure.transform.localScale = Vector3.one * scale;
            return figure;
        }
    }
}
