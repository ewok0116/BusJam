using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BusJam.Game.Presentation.Animation
{
    /// <summary>
    /// Event Queue pattern: game logic resolves instantly and emits events; the view turns
    /// each event into an animation and plays them strictly in order. This decouples
    /// *when* something happens in the rules from *when* it is shown, so chained effects
    /// (bus leaves -> next arrives -> waiting passengers board) always read correctly and
    /// fast taps can never create race conditions.
    /// </summary>
    public sealed class AnimationQueue : MonoBehaviour
    {
        private readonly Queue<Func<IEnumerator>> _queue = new Queue<Func<IEnumerator>>();
        private bool _running;

        public bool IsIdle => !_running && _queue.Count == 0;

        /// <summary>Plays faster when the player taps faster than animations finish.</summary>
        public float SpeedMultiplier => Mathf.Min(1f + _queue.Count * 0.35f, 3f);

        public void Enqueue(Func<IEnumerator> animation)
        {
            _queue.Enqueue(animation);
            // A bool (not the Coroutine handle) tracks the runner: an animation that finishes
            // without yielding would complete Run() synchronously inside StartCoroutine.
            if (!_running) StartCoroutine(Run());
        }

        public void Clear()
        {
            StopAllCoroutines();
            _running = false;
            _queue.Clear();
        }

        private IEnumerator Run()
        {
            _running = true;
            while (_queue.Count > 0)
            {
                var next = _queue.Dequeue();
                yield return next();
            }
            _running = false;
        }
    }
}
