using System;
using System.Collections;
using UnityEngine;

namespace BusJam.Game.Presentation.Animation
{
    /// <summary>
    /// Event Queue pattern with dependencies: game logic resolves instantly and emits events; the view
    /// turns each event into an animation step. A step starts as soon as the steps it depends on are done,
    /// so independent animations (two passengers walking) play at the same time, while chained effects
    /// (passengers sit down -> bus leaves -> next bus arrives -> waiting passengers board) still play in order.
    /// </summary>
    public sealed class AnimationQueue : MonoBehaviour
    {
        /// <summary>Handle to a scheduled animation; other steps can wait for it.</summary>
        public sealed class Step
        {
            public bool Done { get; internal set; }
        }

        private int _active;
        private int _generation;

        /// <summary>True when no animation is running or waiting.</summary>
        public bool IsIdle => _active == 0;

        /// <summary>Schedules an animation that starts once every step in <paramref name="after"/> is done (nulls are ignored).</summary>
        public Step Run(Func<IEnumerator> animation, params Step[] after)
        {
            var step = new Step();
            _active++;
            StartCoroutine(Execute(step, animation, after, _generation));
            return step;
        }

        /// <summary>Stops everything (level reload). Steps from before the clear never complete.</summary>
        public void Clear()
        {
            StopAllCoroutines();
            _generation++;
            _active = 0;
        }

        private IEnumerator Execute(Step step, Func<IEnumerator> animation, Step[] after, int generation)
        {
            if (after != null)
            {
                foreach (var dependency in after)
                {
                    while (dependency != null && !dependency.Done) yield return null;
                }
            }

            yield return animation();

            step.Done = true;
            if (generation == _generation) _active--;
        }
    }
}
