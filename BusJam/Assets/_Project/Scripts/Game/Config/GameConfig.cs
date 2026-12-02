using System;
using BusJam.Core.Data;
using BusJam.Game.Presentation.Views;
using UnityEngine;

namespace BusJam.Game.Config
{
    /// <summary>
    /// Designer-facing configuration asset. Everything that is "content" rather than "code"
    /// lives here: passenger colours, prefabs, board materials, timings and camera framing.
    /// Create via Assets > Create > Bus Jam > Game Config (Bus Jam > Setup Project creates one).
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Bus Jam/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Passenger types (Type Object: colours are data, not classes)")]
        public PassengerTypeEntry[] passengerTypes =
        {
            new PassengerTypeEntry("R", "Red", new Color(0.90f, 0.22f, 0.21f)),
            new PassengerTypeEntry("B", "Blue", new Color(0.12f, 0.53f, 0.90f)),
            new PassengerTypeEntry("G", "Green", new Color(0.26f, 0.63f, 0.28f)),
            new PassengerTypeEntry("Y", "Yellow", new Color(0.99f, 0.85f, 0.21f)),
            new PassengerTypeEntry("P", "Purple", new Color(0.56f, 0.14f, 0.67f)),
            new PassengerTypeEntry("O", "Orange", new Color(0.98f, 0.55f, 0.0f))
        };

        [Header("Special looks (data: one entry per trait code / bus tag)")]
        [Tooltip("Looks of special passengers by trait code. Secret and ice looks come from their state (see PassengerView).")]
        public MarkerVisual[] passengerMarkers =
        {
            new MarkerVisual("R", "R", new Color(1f, 0.85f, 0.2f))
        };
        [Tooltip("Looks of special buses by tag (R = reserved).")]
        public MarkerVisual[] busMarkers =
        {
            new MarkerVisual("R", "R", new Color(1f, 0.85f, 0.2f))
        };

        [Header("Prefabs")]
        public PassengerView passengerPrefab;
        public BusView busPrefab;
        [Tooltip("Walkable cell tile. Pivot on its top surface.")]
        public GameObject tilePrefab;
        [Tooltip("Placed on wall ('#') cells. Pivot at its base.")]
        public GameObject obstaclePrefab;

        [Header("Board")]
        public float cellSize = 1f;
        [Tooltip("Plate under the grid.")]
        public Material boardMaterial;
        [Tooltip("Raised frame around the grid.")]
        public Material frameMaterial;
        public float boardPadding = 0.12f;
        public float frameThickness = 0.22f;
        [Tooltip("Height of the board plate surface (obstacles stand on it).")]
        public float boardPlateHeight = -0.14f;

        [Header("Motion")]
        public float walkSpeed = 9f;
        public float busDriveTime = 1.1f;
        public float busShiftTime = 0.6f;

        [Header("Camera")]
        [Range(45f, 89f)] public float cameraPitch = 68f;
        [Range(20f, 60f)] public float cameraFieldOfView = 32f;
        [Tooltip("Extra world-space margin around the content.")]
        public float cameraPadding = 0.3f;
        [Tooltip("Shifts the framing so top HUD elements do not cover the bus.")]
        public float cameraTopOffset = 0.35f;
        [Tooltip("Empty space kept below the board (world units) so the booster bar does not cover it.")]
        public float cameraBottomReserve = 1.6f;
        [Tooltip("Empty space kept above the buses (world units) so the level, timer and settings badges do not cover them.")]
        public float cameraTopReserve = 1.2f;

        private PassengerTypeCatalog _catalog;

        /// <summary>Core-side view of the passenger types (used by the validator / editor).</summary>
        public PassengerTypeCatalog BuildCatalog()
        {
            if (_catalog != null) return _catalog;

            var types = new PassengerType[passengerTypes.Length];
            for (int i = 0; i < passengerTypes.Length; i++)
            {
                var e = passengerTypes[i];
                types[i] = new PassengerType
                {
                    code = e.code,
                    displayName = e.displayName,
                    hexColor = "#" + ColorUtility.ToHtmlStringRGB(e.color)
                };
            }

            _catalog = new PassengerTypeCatalog { types = types };
            return _catalog;
        }

        public Color GetColor(char code)
        {
            foreach (var e in passengerTypes)
            {
                if (!string.IsNullOrEmpty(e.code) && e.code[0] == code) return e.color;
            }
            return Color.magenta;
        }

        /// <summary>Look for a passenger trait code; null for regular passengers or unknown codes.</summary>
        public MarkerVisual GetPassengerMarker(char traitCode) => Find(passengerMarkers, traitCode);

        /// <summary>Look for a bus tag; null for regular buses or unknown tags.</summary>
        public MarkerVisual GetBusMarker(char busTag) => Find(busMarkers, busTag);

        private static MarkerVisual Find(MarkerVisual[] markers, char code)
        {
            if (markers == null) return null;
            foreach (var m in markers) if (m != null && m.Matches(code)) return m;
            return null;
        }

        private void OnValidate() => _catalog = null;
    }

    [Serializable]
    public sealed class PassengerTypeEntry
    {
        [Tooltip("Single character used in level files, e.g. R.")]
        public string code;
        public string displayName;
        public Color color = Color.white;

        public PassengerTypeEntry(string code, string displayName, Color color)
        {
            this.code = code;
            this.displayName = displayName;
            this.color = color;
        }
    }
}
