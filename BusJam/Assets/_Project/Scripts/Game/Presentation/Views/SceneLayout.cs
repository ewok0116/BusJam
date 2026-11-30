using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Scene-authored layout anchors. Designers move these transforms in the scene to change
    /// where the board, waiting slots and bus line are; the code reads positions from them.
    /// Gizmos show the anchors in the Scene view.
    /// </summary>
    public sealed class SceneLayout : MonoBehaviour
    {
        [Tooltip("Centre of the grid's top edge (the exit side). Row 0 sits just below it.")]
        [SerializeField] private Transform boardAnchor;

        [Tooltip("Waiting slots in order. Their count is the waiting-area capacity.")]
        [SerializeField] private Transform[] waitingSlots;

        [Tooltip("Where the active bus stops.")]
        [SerializeField] private Transform busStop;

        [Tooltip("Where passengers walk to before boarding.")]
        [SerializeField] private Transform busDoor;

        [Tooltip("Where a full bus drives to before it disappears.")]
        [SerializeField] private Transform busDeparture;

        [Tooltip("Distance between buses waiting in line (to the left of the stop).")]
        [SerializeField] private float busSpacing = 4.75f;

        public Transform BoardAnchor => boardAnchor;
        public Transform[] WaitingSlots => waitingSlots;
        public Transform BusStop => busStop;
        public Transform BusDoor => busDoor;
        public Transform BusDeparture => busDeparture;
        public float BusSpacing => busSpacing;

        public bool IsValid(out string error)
        {
            error = null;
            if (boardAnchor == null) error = "Board Anchor is not assigned.";
            else if (waitingSlots == null || waitingSlots.Length == 0) error = "No waiting slots assigned.";
            else if (busStop == null || busDoor == null || busDeparture == null) error = "Bus Stop / Door / Departure is not assigned.";
            return error == null;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            if (boardAnchor != null) Gizmos.DrawWireCube(boardAnchor.position, new Vector3(1f, 0.05f, 0.1f));
            Gizmos.color = Color.yellow;
            if (waitingSlots != null)
                foreach (var s in waitingSlots) if (s != null) Gizmos.DrawWireSphere(s.position, 0.25f);
            Gizmos.color = Color.green;
            if (busStop != null) Gizmos.DrawWireCube(busStop.position + Vector3.up * 0.5f, new Vector3(busSpacing - 0.4f, 1f, 1.6f));
            Gizmos.color = Color.magenta;
            if (busDoor != null) Gizmos.DrawWireSphere(busDoor.position, 0.2f);
            if (busDeparture != null) Gizmos.DrawWireSphere(busDeparture.position, 0.3f);
        }
    }
}
