using System;
using System.Collections;
using System.Collections.Generic;
using BusJam.Core.Model;
using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Component on the Passenger prefab. The prefab root sits on the ground (pivot at the
    /// feet); the model is a child. References are assigned in the prefab (auto-filled by
    /// Reset/OnValidate), so swapping the model only means editing the prefab.
    /// Knows nothing about rules, only how to look and move.
    /// </summary>
    public sealed class PassengerView : MonoBehaviour
    {
        private static readonly int IdleState = Animator.StringToHash("Idle");
        private static readonly int WalkState = Animator.StringToHash("Walk");

        [Tooltip("Renderers that take the passenger colour. The model should be white/light grey.")]
        [SerializeField] private Renderer[] tintRenderers;
        [Tooltip("Optional. Uses states named 'Idle' and 'Walk' when present.")]
        [SerializeField] private Animator animator;
        [Tooltip("Collider used for tap detection (on the root).")]
        [SerializeField] private Collider hitCollider;

        [Header("Open / blocked look")]
        [Tooltip("How much a passenger with a free path is lifted toward white (0 = own colour, 1 = white).")]
        [Range(0f, 1f)][SerializeField] private float openBrighten = 0.15f;
        [Tooltip("How much a blocked passenger is pulled toward black (0 = own colour, 1 = black).")]
        [Range(0f, 1f)][SerializeField] private float blockedDarken = 0.65f;

        private static readonly Color HiddenColor = new Color(0.22f, 0.22f, 0.26f);
        private static readonly Color IceColor = new Color(0.72f, 0.90f, 1f);
        private static readonly Color ReservedLabelColor = new Color(1f, 0.85f, 0.2f);

        private Color _baseColor;
        private Coroutine _shake;
        private bool _reserved;
        private BillboardLabel _label;

        public int PassengerId { get; private set; }
        public GridPos Cell { get; private set; }

        private void Awake()
        {
            if (animator != null) animator.applyRootMotion = false; // movement is driven by code

            // Trait marker floats above the head (height measured from the model).
            float top = 0.9f;
            if (tintRenderers != null && tintRenderers.Length > 0)
            {
                var bounds = tintRenderers[0].bounds;
                foreach (var r in tintRenderers) if (r != null) bounds.Encapsulate(r.bounds);
                top = bounds.max.y - transform.position.y;
            }
            _label = BillboardLabel.Create(transform, new Vector3(0f, top + 0.25f, 0f), 3.2f);
        }

        public void Setup(int passengerId, GridPos cell, Color color, Vector3 groundPosition, bool interactable, bool reserved = false)
        {
            PassengerId = passengerId;
            Cell = cell;
            _baseColor = color;
            _reserved = reserved;
            transform.localRotation = Quaternion.identity;
            transform.position = groundPosition;
            SetState(false, 0, false);
            SetInteractable(interactable);
            PlayState(IdleState);
        }

        /// <summary>
        /// Visual state from the rules: secret passengers are dark with "?", iced ones are icy with the
        /// moves left, reserved ones carry an "R", and blocked ones are drawn darker.
        /// </summary>
        public void SetState(bool hidden, int iceMovesLeft, bool blocked)
        {
            Color color;
            string label;

            if (hidden)
            {
                color = HiddenColor;
                label = "?";
            }
            else if (iceMovesLeft > 0)
            {
                color = Color.Lerp(_baseColor, IceColor, 0.6f);
                label = iceMovesLeft.ToString();
            }
            else
            {
                color = blocked
                    ? Color.Lerp(_baseColor, Color.black, blockedDarken)
                    : Color.Lerp(_baseColor, Color.white, openBrighten);
                label = _reserved ? "R" : string.Empty;
            }

            ColorPainter.Paint(tintRenderers, color);
            if (_label != null)
            {
                _label.SetText(label);
                _label.SetColor(label == "R" ? ReservedLabelColor : Color.white);
            }
        }

        public void SetInteractable(bool interactable)
        {
            if (hitCollider != null) hitCollider.enabled = interactable;
        }

        /// <summary>Passengers without a free path are drawn darker, like in the original game.</summary>
        public void SetBlocked(bool blocked) => SetState(false, 0, blocked);

        public void SitDown(Transform seat)
        {
            SetInteractable(false);
            SetBlocked(false);
            transform.SetParent(seat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            PlayState(IdleState);
        }

        public IEnumerator MoveAlong(IReadOnlyList<Vector3> groundPoints, Func<float> speed)
        {
            PlayState(WalkState);
            foreach (var target in groundPoints)
            {
                while ((transform.position - target).sqrMagnitude > 0.0004f)
                {
                    var dir = target - transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir);

                    transform.position = Vector3.MoveTowards(transform.position, target, speed() * Time.deltaTime);
                    yield return null;
                }
                transform.position = target;
            }
            PlayState(IdleState);
        }

        /// <summary>Feedback for an invalid tap.</summary>
        public void Shake()
        {
            if (_shake != null) StopCoroutine(_shake);
            _shake = StartCoroutine(ShakeRoutine());
        }

        private IEnumerator ShakeRoutine()
        {
            var origin = transform.position;
            const float duration = 0.25f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float offset = Mathf.Sin(t * 60f) * 0.08f * (1f - t / duration);
                transform.position = origin + Vector3.right * offset;
                yield return null;
            }
            transform.position = origin;
            _shake = null;
        }

        private void OnDisable() => _shake = null;

        private void PlayState(int stateHash)
        {
            if (animator == null || animator.runtimeAnimatorController == null || !animator.isActiveAndEnabled) return;
            if (animator.HasState(0, stateHash)) animator.CrossFade(stateHash, 0.1f);
        }

        private void Reset() => AutoAssign();

        private void OnValidate()
        {
            if (tintRenderers == null || tintRenderers.Length == 0 || hitCollider == null) AutoAssign();
        }

        private void AutoAssign()
        {
            tintRenderers = GetComponentsInChildren<Renderer>(true);
            animator = GetComponentInChildren<Animator>(true);
            hitCollider = GetComponent<Collider>();
        }
    }
}