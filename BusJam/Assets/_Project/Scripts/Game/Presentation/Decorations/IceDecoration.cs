using BusJam.Game.Presentation.Views;
using UnityEngine;

namespace BusJam.Game.Presentation.Decorations
{
    /// <summary>
    /// Ice block around a frozen passenger. It cracks step by step on the last moves and
    /// pops and shrinks away when the ice breaks.
    /// Lives on the IceBlock marker prefab, assigned to the ice codes (1-9) in GameConfig > Passenger Markers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IceDecoration : MonoBehaviour, IPassengerDecoration
    {
        [Tooltip("Ice models from whole to most broken (e.g. whole, cracked, half broken). The last moves show the " +
                 "broken ones: 1 move left = last model, 2 left = the one before... More moves left = the first (whole) one. " +
                 "The first model is fitted to the passenger; the others get the same placement.")]
        [SerializeField] private GameObject[] stages;
        [Tooltip("Block size relative to the passenger body, per axis (1 = tight fit).")]
        [SerializeField] private Vector3 padding = new Vector3(1.35f, 1.12f, 1.35f);
        [SerializeField] private Vector3 offset = Vector3.zero;
        [Tooltip("Also show the number of moves left on top of the ice.")]
        [SerializeField] private bool showCount = false;
        [Tooltip("Length of the pop + shrink when the ice breaks (0 = disappears at once).")]
        [SerializeField] private float breakTime = 0.3f;

        [Header("Frozen body colour")]
        [Tooltip("Colour the passenger's body is pulled toward while frozen.")]
        [SerializeField] private Color bodyTint = new Color(0.72f, 0.90f, 1f);
        [Tooltip("0 = own colour, 1 = fully the tint colour.")]
        [Range(0f, 1f)] [SerializeField] private float bodyTintAmount = 0.6f;

        private IceShell _shell;

        public bool ShowsFrozenState => HasModels && !showCount;

        private bool HasModels => stages != null && stages.Length > 0 && stages[0] != null;

        public void Init(Transform passenger, Bounds bodyLocal) => _shell = new IceShell(this, passenger, stages, bodyLocal);

        public Color TintBody(in PassengerVisualState state, Color color) =>
            state.Frozen && !state.Hidden ? Color.Lerp(color, bodyTint, bodyTintAmount) : color;

        public void ResetVisual() => _shell?.Hide();

        public void Apply(in PassengerVisualState state)
        {
            if (_shell == null || !HasModels) return;
            if (state.Hidden) _shell.Hide();
            else if (state.Frozen) _shell.Show(StageFor(state.FrozenMovesLeft), padding, offset);
            else _shell.Break(breakTime);
        }

        /// <summary>1 move left = most broken model, 2 = the one before, ... capped at the whole block.</summary>
        private int StageFor(int movesLeft) => Mathf.Clamp(stages.Length - movesLeft, 0, stages.Length - 1);

        // The block hangs under the passenger, not under this object: remove it with us.
        private void OnDestroy() => _shell?.Dispose();
    }
}
