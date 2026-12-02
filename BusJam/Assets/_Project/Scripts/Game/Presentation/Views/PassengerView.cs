using System;
using System.Collections;
using System.Collections.Generic;
using BusJam.Core.Model;
using BusJam.Game.Config;
using BusJam.Game.Presentation.Decorations;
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
        private static readonly int SitState = Animator.StringToHash("Sit");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static MaterialPropertyBlock _outlineBlock;

        [Tooltip("Renderers that take the passenger colour. The model should be white/light grey.")]
        [SerializeField] private Renderer[] tintRenderers;
        [Tooltip("Optional. Uses states named 'Idle', 'Walk' and 'Sit' when present.")]
        [SerializeField] private Animator animator;
        [Tooltip("Bone that hats and other trait accessories follow (so they move with the head when walking or sitting). " +
                 "Empty = a child named \"Head\" is used; none = the accessory stays on the root.")]
        [SerializeField] private Transform accessoryAnchor;
        [Tooltip("Raises a seated passenger above the seat anchor (world units). Increase if passengers sink into the seats.")]
        [SerializeField] private float seatedHeight = 0.1f;
        [Tooltip("Collider used for tap detection (on the root).")]
        [SerializeField] private Collider hitCollider;

        [Header("Look")]
        [Tooltip("Body material. PassengerToon gives the bright cartoon look and supports the outline. Empty = keep the model's own material.")]
        [SerializeField] private Material bodyMaterial;

        [Header("Outline: passengers you can tap")]
        [SerializeField] private bool outlineSelectable = true;
        [SerializeField] private Color outlineColor = Color.black;
        [Tooltip("Thickness on screen (0.006 = thin). Needs the PassengerToon material.")]
        [Range(0f, 0.03f)] [SerializeField] private float outlineWidth = 0.006f;

        [Header("Outline: all other passengers (blocked, waiting, on a bus)")]
        [SerializeField] private Color otherOutlineColor = Color.black;
        [Tooltip("0 = no outline.")]
        [Range(0f, 0.03f)] [SerializeField] private float otherOutlineWidth = 0.003f;

        [Header("Open / blocked look")]
        [Tooltip("How much a passenger with a free path is lifted toward white (0 = own colour, 1 = white).")]
        [Range(0f, 1f)] [SerializeField] private float openBrighten = 0.15f;
        [Tooltip("How much a blocked passenger is pulled toward black (0 = own colour, 1 = black).")]
        [Range(0f, 1f)] [SerializeField] private float blockedDarken = 0.65f;

        [Header("Head label (\"?\" on secret passengers)")]
        [Tooltip("Height of the label above the top of the head.")]
        [SerializeField] private float labelHeight = 0.08f;
        [SerializeField] private float labelSize = 2.2f;

        [Header("Hidden look (any trait that hides a passenger's colour uses it)")]
        [SerializeField] private Color hiddenColor = new Color(0.22f, 0.22f, 0.26f);

        private Color _baseColor;
        private bool _blocked;
        private bool _interactable;
        private Coroutine _shake;
        private MarkerDisplay _marker;

        public int PassengerId { get; private set; }
        public GridPos Cell { get; private set; }

        private void Awake()
        {
            if (animator != null) animator.applyRootMotion = false; // movement is driven by code

            if (bodyMaterial != null && tintRenderers != null)
            {
                foreach (var r in tintRenderers)
                {
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = bodyMaterial;
                    r.sharedMaterials = mats;
                }
            }

            // Trait marker floats above the head (height measured from the model).
            float top = 0.9f;
            var body = new Bounds(new Vector3(0f, 0.45f, 0f), new Vector3(0.4f, 0.9f, 0.4f));
            if (tintRenderers != null && tintRenderers.Length > 0)
            {
                var bounds = tintRenderers[0].bounds;
                foreach (var r in tintRenderers) if (r != null) bounds.Encapsulate(r.bounds);
                // Local units: labels and accessories are children of this (possibly scaled) root.
                top = (bounds.max.y - transform.position.y) / Mathf.Max(0.0001f, transform.lossyScale.y);
                var s = transform.lossyScale;
                body = new Bounds(transform.InverseTransformPoint(bounds.center),
                    new Vector3(bounds.size.x / Mathf.Max(0.0001f, s.x), bounds.size.y / Mathf.Max(0.0001f, s.y), bounds.size.z / Mathf.Max(0.0001f, s.z)));
            }
            var label = BillboardLabel.Create(transform, new Vector3(0f, top + labelHeight, 0f), labelSize);
            // Accessories follow the head bone. Its pose is measured here, before the animator first runs,
            // so the hat sits the same way whatever pose the passenger is in when the hat is put on.
            if (accessoryAnchor == null) accessoryAnchor = FindChild(transform, "Head");
            var anchorRest = accessoryAnchor != null
                ? transform.worldToLocalMatrix * accessoryAnchor.localToWorldMatrix
                : Matrix4x4.identity;
            _marker = new MarkerDisplay(transform, label, top, body, accessoryAnchor, anchorRest);
        }

        /// <summary>Camera that "Face Camera" accessories turn toward. Given by BoardView (from the composition root).</summary>
        public void SetViewCamera(Transform viewCamera) => _marker.ViewCamera = viewCamera;

        /// <param name="marker">Look of the passenger's trait from GameConfig (null = regular passenger).</param>
        public void Setup(int passengerId, GridPos cell, Color color, Vector3 groundPosition, bool interactable, MarkerVisual marker = null)
        {
            PassengerId = passengerId;
            Cell = cell;
            _baseColor = color;
            _marker.Set(marker);
            transform.localRotation = Quaternion.identity;
            transform.position = groundPosition;
            SetState(false, 0, false);
            SetInteractable(interactable);
            PlayState(IdleState);
        }

        /// <summary>
        /// Visual state from the rules. Hidden and frozen are generic states (any trait can cause them);
        /// otherwise the trait's own marker from GameConfig is shown. Blocked passengers are darker.
        /// </summary>
        public void SetState(bool hidden, int iceMovesLeft, bool blocked)
        {
            Color color;
            if (hidden)
            {
                color = hiddenColor;
                _marker.ShowOverride("?", Color.white, showAccessory: false);
            }
            else if (iceMovesLeft > 0)
            {
                color = _baseColor; // the ice decoration (if any) tints the body, see below
                string count = _marker.ShowsFrozenState ? string.Empty : iceMovesLeft.ToString();
                _marker.ShowOverride(count, Color.white, showAccessory: true);
            }
            else
            {
                color = blocked
                    ? Color.Lerp(_baseColor, Color.black, blockedDarken)
                    : Color.Lerp(_baseColor, Color.white, openBrighten);
                _marker.ShowOwn();
            }

            var state = new PassengerVisualState(hidden, iceMovesLeft, blocked);
            color = _marker.TintBody(state, color); // e.g. the ice decoration makes frozen passengers icy
            ColorPainter.Paint(tintRenderers, color);
            _marker.Apply(state); // trait looks with a decoration script (ice block, ...)
            _blocked = blocked;
            ApplyOutline();
        }

        /// <summary>Tappable passengers get the main outline; everyone else gets the "other" outline.</summary>
        private void ApplyOutline()
        {
            if (tintRenderers == null) return;
            bool tappable = outlineSelectable && _interactable && !_blocked;
            float width = tappable ? outlineWidth : otherOutlineWidth;
            var color = tappable ? outlineColor : otherOutlineColor;
            _outlineBlock ??= new MaterialPropertyBlock();
            foreach (var r in tintRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_outlineBlock);
                _outlineBlock.SetColor(OutlineColorId, color);
                _outlineBlock.SetFloat(OutlineWidthId, width);
                r.SetPropertyBlock(_outlineBlock);
            }
        }

        /// <summary>Back to the default facing used on the board.</summary>
        public void FaceForward() => transform.localRotation = Quaternion.identity;

        public void SetInteractable(bool interactable)
        {
            if (hitCollider != null) hitCollider.enabled = interactable;
            _interactable = interactable;
            ApplyOutline();
        }

        /// <summary>Passengers without a free path are drawn darker, like in the original game.</summary>
        public void SetBlocked(bool blocked) => SetState(false, 0, blocked);

        public void SitDown(Transform seat)
        {
            SetInteractable(false);
            SetBlocked(false);
            transform.SetParent(seat, false);
            transform.localPosition = Vector3.up * seatedHeight;
            transform.localRotation = Quaternion.identity;
            // Sits if the animator has a "Sit" state, otherwise stands on the seat.
            PlayState(HasState(SitState) ? SitState : IdleState);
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

        /// <summary>
        /// Walks toward a target that may change on the way (e.g. a waiting slot that becomes the bus door
        /// when the bus pulls in). Standing on the current target, it waits idle until <paramref name="isFinal"/>
        /// says this target is the last one.
        /// </summary>
        public IEnumerator Follow(Func<Vector3> target, Func<float> speed, Func<bool> isFinal)
        {
            bool walking = false;
            while (true)
            {
                var goal = target();
                var dir = goal - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude <= 0.0004f)
                {
                    transform.position = goal;
                    if (isFinal()) break;
                    if (walking) { PlayState(IdleState); walking = false; }
                    yield return null;
                    continue;
                }

                if (!walking) { PlayState(WalkState); walking = true; }
                transform.rotation = Quaternion.LookRotation(dir);
                transform.position = Vector3.MoveTowards(transform.position, goal, speed() * Time.deltaTime);
                yield return null;
            }
            if (walking) PlayState(IdleState);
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

        private static Transform FindChild(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName) return child;
                var found = FindChild(child, childName);
                if (found != null) return found;
            }
            return null;
        }

        private bool HasState(int stateHash) =>
            animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled && animator.HasState(0, stateHash);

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
