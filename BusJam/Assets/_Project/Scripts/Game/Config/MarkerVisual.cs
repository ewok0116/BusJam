using System;
using UnityEngine;

namespace BusJam.Game.Config
{
    /// <summary>
    /// How a special passenger trait or bus kind looks: a label above it and/or an accessory prefab
    /// (e.g. a cape or a hat). Pure data in <see cref="GameConfig"/>, so a new look needs no code.
    /// </summary>
    [Serializable]
    public sealed class MarkerVisual
    {
        [Tooltip("Trait code (modifier character, e.g. R) or bus tag. Several codes: a range \"1-9\" or a list \"A,B\".")]
        public string code;
        [Tooltip("Text shown above the passenger / bus. Empty = no label.")]
        public string label;
        public Color labelColor = Color.white;
        [Tooltip("Optional prefab attached to the passenger / bus (hat, flag...). If it has an IPassengerDecoration " +
                 "script (e.g. IceDecoration) it also reacts to the passenger's state.")]
        public GameObject accessoryPrefab;
        [Tooltip("Accessory position relative to the top of the model.")]
        public Vector3 accessoryOffset;
        [Tooltip("Accessory rotation in degrees (e.g. 0,180,0 to turn it around).")]
        public Vector3 accessoryRotation;
        [Tooltip("Accessory size multiplier.")]
        public float accessoryScale = 1f;
        [Tooltip("Keep the accessory turned toward the camera (around the vertical axis), whichever way the " +
                 "passenger faces. Rotation above is then relative to the camera, e.g. to keep a logo readable.")]
        public bool faceCamera;

        public MarkerVisual() { }

        public MarkerVisual(string code, string label, Color labelColor)
        {
            this.code = code;
            this.label = label;
            this.labelColor = labelColor;
        }

        public bool Matches(char value)
        {
            if (string.IsNullOrEmpty(code)) return false;
            if (code.Length == 3 && code[1] == '-') return value >= code[0] && value <= code[2]; // range, e.g. 1-9
            foreach (var part in code.Split(','))
            {
                var c = part.Trim();
                if (c.Length > 0 && c[0] == value) return true;
            }
            return false;
        }
    }
}
