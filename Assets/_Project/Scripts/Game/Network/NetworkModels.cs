using System;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The pieces of a pipe or cable network.</summary>
    public sealed class NetworkModels : ScriptableObject
    {
        /// <summary>The five shapes in the order of <see cref="Shapes"/>.</summary>
        public Mesh[] pipes, cables;
        public Mesh pump, generator, house, window, strip;
        public Material material, rusted, water, power, dark, lit, board, frame;

        /// <summary>The open ends of the shapes as they are modelled: end, straight, bend, tee and cross.</summary>
        public static readonly Sides[] Shapes =
        {
            Sides.Up, Sides.Up | Sides.Down, Sides.Up | Sides.Right, Sides.Up | Sides.Right | Sides.Down, Sides.Up | Sides.Right | Sides.Down | Sides.Left
        };

        /// <summary>Which shape has these open ends, and after how many quarter turns.</summary>
        public static (int shape, int turns) Fit(Sides sides)
        {
            for (int shape = 0; shape < Shapes.Length; shape++)
            {
                Sides turned = Shapes[shape];
                for (int turns = 0; turns < 4; turns++, turned = NetworkPuzzle.Clockwise(turned))
                    if (turned == sides) return (shape, turns);
            }
            throw new ArgumentException($"No tile is open to {sides}.");
        }

        /// <summary>The way a side points on the board, which is seen from the street: up leads to the building.</summary>
        public static Vector3 Direction(int side) => side == 0 ? Vector3.back : side == 1 ? Vector3.left : side == 2 ? Vector3.forward : Vector3.right;

        /// <summary>A quarter turn clockwise, seen from above.</summary>
        public static Quaternion Turned(int turns) => Quaternion.Euler(0f, 90f * turns, 0f);
    }
}
