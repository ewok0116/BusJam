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

        private Color _baseColor;
        private Coroutine _shake;

        public int PassengerId { get; private set; }
        public GridPos Cell { get; private set; }

        private void Awake()
        {
            if (animator != null) animator.applyRootMotion = false; // movement is driven by code
        }

        public void Setup(int passengerId, GridPos cell, Color color, Vector3 groundPosition, bool interactable)
        {
            PassengerId = passengerId;
            Cell = cell;
            _baseColor = color;
            transform.localRotation = Quaternion.identity;
            transform.position = groundPosition;
            SetBlocked(false);
            SetInteractable(interactable);
            PlayState(IdleState);
        }

        public void SetInteractable(bool interactable)
        {
            if (hitCollider != null) hitCollider.enabled = interactable;
        }

        /// <summary>Passengers without a free path are drawn darker, like in the original game.</summary>
        public void SetBlocked(bool blocked)
        {
            var color = blocked ? Color.Lerp(_baseColor, Color.black, 0.45f) : _baseColor;
            ColorPainter.Paint(tintRenderers, color);
        }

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
