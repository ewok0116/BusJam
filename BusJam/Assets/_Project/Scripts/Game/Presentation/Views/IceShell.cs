using System.Collections;
using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Ice block around a frozen passenger, with optional damage stages (whole → cracked → half broken).
    /// The first model is fitted to the passenger's body bounds (times <c>padding</c>); the other stages get
    /// the same placement, so all stage models should share one size/pivot (whole block = reference).
    /// Plain class so the decoration only calls Show / Break / Hide.
    /// </summary>
    public sealed class IceShell
    {
        private readonly MonoBehaviour _host;   // runs the animations
        private readonly Transform _parent;     // the passenger; the block is fitted in its space
        private readonly GameObject[] _prefabs;
        private readonly GameObject[] _models;
        private readonly Bounds _body;          // passenger body, in the parent's local space
        private Vector3 _fittedScale, _fittedPosition;
        private bool _fitted;
        private Vector3 _fitPadding, _fitOffset;
        private int _current = -1;              // stage on screen, -1 = none
        private Coroutine _anim;

        public bool Visible => _current >= 0;

        public IceShell(MonoBehaviour host, Transform parent, GameObject[] stagePrefabs, Bounds bodyLocal)
        {
            _host = host;
            _parent = parent;
            _prefabs = stagePrefabs ?? new GameObject[0];
            _models = new GameObject[_prefabs.Length];
            _body = bodyLocal;
        }

        /// <summary>Shows a stage (0 = whole block). Switching to a more broken stage plays a small pop.</summary>
        public void Show(int stage, Vector3 padding, Vector3 offset)
        {
            stage = Mathf.Clamp(stage, 0, _prefabs.Length - 1);
            if (stage < 0 || _prefabs[stage] == null) return;
            StopAnim();

            // Fitting searches renderers and measures bounds, so it runs only the first time
            // or when padding/offset were changed in the Inspector, not on every move.
            if (!_fitted || padding != _fitPadding || offset != _fitOffset)
            {
                Fit(padding, offset);
                _fitted = true;
                _fitPadding = padding;
                _fitOffset = offset;
                foreach (var m in _models) Place(m);
            }

            int previous = _current;
            for (int i = 0; i < _models.Length; i++)
                if (_models[i] != null && i != stage) _models[i].SetActive(false);
            var model = Model(stage);
            model.SetActive(true);
            _current = stage;

            if (previous >= 0 && previous != stage && _host.isActiveAndEnabled)
                _anim = _host.StartCoroutine(PopRoutine(model.transform, 0.18f));
        }

        /// <summary>Removes the block at once (used when a passenger is set up again).</summary>
        public void Hide()
        {
            StopAnim();
            foreach (var m in _models) if (m != null) m.SetActive(false);
            _current = -1;
        }

        /// <summary>Thaw: a small pop, then the block shrinks away.</summary>
        public void Break(float duration)
        {
            if (!Visible) return;
            StopAnim();
            var model = _models[_current];
            _current = -1;
            if (duration <= 0f || !_host.isActiveAndEnabled) { model.SetActive(false); return; }
            _anim = _host.StartCoroutine(BreakRoutine(model, duration));
        }

        public void Dispose()
        {
            for (int i = 0; i < _models.Length; i++)
            {
                if (_models[i] != null) Object.Destroy(_models[i]);
                _models[i] = null;
            }
            _fitted = false;
            _current = -1;
        }

        private GameObject Model(int stage)
        {
            if (_models[stage] == null)
            {
                _models[stage] = Object.Instantiate(_prefabs[stage], _parent);
                Place(_models[stage]);
            }
            return _models[stage];
        }

        private void Place(GameObject model)
        {
            if (model == null) return;
            var t = model.transform;
            t.localRotation = Quaternion.identity;
            t.localPosition = _fittedPosition;
            t.localScale = _fittedScale;
        }

        private IEnumerator PopRoutine(Transform t, float duration)
        {
            for (float e = 0f; e < duration; e += Time.deltaTime)
            {
                t.localScale = _fittedScale * (1f + 0.12f * Mathf.Sin(e / duration * Mathf.PI));
                yield return null;
            }
            t.localScale = _fittedScale;
            _anim = null;
        }

        private IEnumerator BreakRoutine(GameObject model, float duration)
        {
            var t = model.transform;
            float pop = duration * 0.35f;
            for (float e = 0f; e < duration; e += Time.deltaTime)
            {
                float k = e < pop
                    ? Mathf.Lerp(1f, 1.15f, e / pop)
                    : Mathf.Lerp(1.15f, 0f, Mathf.SmoothStep(0f, 1f, (e - pop) / (duration - pop)));
                t.localScale = _fittedScale * k;
                yield return null;
            }
            model.SetActive(false);
            t.localScale = _fittedScale;
            _anim = null;
        }

        // Measures the whole block (stage 0) and works out one placement used by every stage.
        private void Fit(Vector3 padding, Vector3 offset)
        {
            int reference = 0;
            while (reference < _prefabs.Length - 1 && _prefabs[reference] == null) reference++;
            var model = Model(reference);
            bool wasActive = model.activeSelf;
            var t = model.transform;
            t.localRotation = Quaternion.identity;
            t.localPosition = Vector3.zero;
            t.localScale = Vector3.one;

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { _fittedScale = Vector3.one; _fittedPosition = offset; return; }
            var world = renderers[0].bounds;
            foreach (var r in renderers) world.Encapsulate(r.bounds);
            var size = Div(world.size, _parent.lossyScale);
            var center = _parent.InverseTransformPoint(world.center);

            var target = Vector3.Scale(_body.size, padding);
            _fittedScale = new Vector3(
                target.x / Mathf.Max(0.0001f, size.x),
                target.y / Mathf.Max(0.0001f, size.y),
                target.z / Mathf.Max(0.0001f, size.z));
            // Bottom of the block on the passenger's feet, centred on the body.
            var bodyBottomCenter = new Vector3(_body.center.x, _body.min.y, _body.center.z);
            var modelBottomCenter = Vector3.Scale(new Vector3(center.x, center.y - size.y * 0.5f, center.z), _fittedScale);
            _fittedPosition = bodyBottomCenter - modelBottomCenter + offset;
            if (!wasActive) model.SetActive(false);
        }

        private static Vector3 Div(Vector3 a, Vector3 b) =>
            new Vector3(a.x / Mathf.Max(0.0001f, b.x), a.y / Mathf.Max(0.0001f, b.y), a.z / Mathf.Max(0.0001f, b.z));

        private void StopAnim()
        {
            if (_anim != null && _host != null) _host.StopCoroutine(_anim);
            _anim = null;
            foreach (var m in _models) if (m != null) m.transform.localScale = _fittedScale;
        }
    }
}
