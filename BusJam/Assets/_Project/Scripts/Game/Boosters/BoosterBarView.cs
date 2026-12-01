using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BusJam.Game.Boosters
{
    /// <summary>
    /// The row of booster buttons under the board. Each button is configured in the prefab with a booster id
    /// and a number of uses per level; this view knows no booster by name, it looks them up in <see cref="BoosterRegistry"/>.
    /// It only works while a level is being played (bound by the game flow); otherwise the buttons are disabled.
    /// </summary>
    public sealed class BoosterBarView : MonoBehaviour
    {
        [Serializable]
        private sealed class Slot
        {
            [Tooltip("Booster id, e.g. \"undo\".")]
            public string boosterId = "undo";
            public Button button;
            [Tooltip("Optional. Shows the uses left.")]
            public TMP_Text countLabel;
            [Tooltip("Uses per level. -1 = unlimited.")]
            public int usesPerLevel = 3;

            [NonSerialized] public IBooster booster;
            [NonSerialized] public int usesLeft;
        }

        [SerializeField] private Slot[] slots = Array.Empty<Slot>();

        private BoosterContext _context;
        private bool _wired;

        /// <summary>Called when a level starts being played. A new session refills the uses.</summary>
        public void Bind(BoosterContext context)
        {
            Wire();
            bool newLevel = _context == null || _context.Session != context.Session;
            _context = context;
            if (newLevel)
                foreach (var slot in slots) slot.usesLeft = slot.usesPerLevel;
            Refresh();
        }

        /// <summary>Called when play stops (win, fail, back to start). Buttons go inactive but keep their uses.</summary>
        public void Unbind()
        {
            if (_context != null) _context = new BoosterContext(_context.Session, _context.Events, () => false);
            Refresh();
        }

        private void Wire()
        {
            if (_wired) return;
            _wired = true;
            foreach (var slot in slots)
            {
                slot.booster = BoosterRegistry.Resolve(slot.boosterId);
                if (slot.booster == null) Debug.LogWarning($"[BusJam] Unknown booster id '{slot.boosterId}'.");
                var s = slot;
                if (slot.button != null) slot.button.onClick.AddListener(() => Press(s));
            }
        }

        private void Press(Slot slot)
        {
            if (_context == null || slot.booster == null || slot.usesLeft == 0) return;
            if (!slot.booster.Use(_context)) return;
            if (slot.usesLeft > 0) slot.usesLeft--;
            _context.Events?.Publish(new BoosterUsed(slot.booster.Id));
            Refresh();
        }

        // Availability changes with every move and animation, so it is checked each frame (a few bools).
        private void Update() => Refresh();

        private void Refresh()
        {
            foreach (var slot in slots)
            {
                bool usable = _context != null && slot.booster != null && slot.usesLeft != 0 && slot.booster.CanUse(_context);
                if (slot.button != null && slot.button.interactable != usable) slot.button.interactable = usable;
                if (slot.countLabel != null)
                {
                    string text = slot.usesLeft < 0 ? string.Empty : slot.usesLeft.ToString();
                    if (slot.countLabel.text != text) slot.countLabel.text = text;
                }
            }
        }
    }
}
