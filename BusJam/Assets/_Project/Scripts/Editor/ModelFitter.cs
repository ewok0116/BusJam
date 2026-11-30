using UnityEngine;

namespace BusJam.EditorTools
{
    /// <summary>
    /// Normalizes imported models of unknown scale (FBX unit settings, Meshy exports, store assets)
    /// to the sizes the game layout expects, and puts their lowest point on the ground.
    /// The model must be a child of an unrotated root located at the origin height.
    /// Returns the scale factor that was applied.
    /// </summary>
    public static class ModelFitter
    {
        public static float FitHeight(Transform root, Transform model, float targetHeight) =>
            Fit(root, model, b => b.size.y, targetHeight);

        /// <summary>
        /// Scales the model so it is at most <paramref name="maxHeight"/> tall AND at most
        /// <paramref name="maxFootprint"/> wide/deep, whichever is more restrictive.
        /// (A character in T/A-pose is much wider than it is deep.)
        /// </summary>
        public static float FitWithin(Transform root, Transform model, float maxHeight, float maxFootprint)
        {
            if (!TryGetBounds(model, out var bounds)) return 1f;

            float height = bounds.size.y;
            float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
            if (height < 0.0001f || footprint < 0.0001f) return 1f;

            // Express the binding constraint as a target height, then reuse Fit.
            float factor = Mathf.Min(maxHeight / height, maxFootprint / footprint);
            return Fit(root, model, b => b.size.y, height * factor);
        }

        public static float FitLengthX(Transform root, Transform model, float targetLength) =>
            Fit(root, model, b => b.size.x, targetLength);

        public static float FitFootprint(Transform root, Transform model, float targetFootprint) =>
            Fit(root, model, b => Mathf.Max(b.size.x, b.size.z), targetFootprint);

        private static float Fit(Transform root, Transform model, System.Func<Bounds, float> measure, float target)
        {
            if (target <= 0f || !TryGetBounds(model, out var bounds)) return 1f;

            float current = measure(bounds);
            if (current < 0.0001f) return 1f;

            float factor = target / current;
            if (factor < 0.0001f || factor > 10000f)
            {
                UnityEngine.Debug.LogWarning($"[BusJam] Skipped fitting '{model.name}': measured size {current} looks wrong.");
                return 1f;
            }
            model.localScale *= factor;

            if (TryGetBounds(model, out bounds))
            {
                var offset = new Vector3(root.position.x - bounds.center.x, root.position.y - bounds.min.y, root.position.z - bounds.center.z);
                model.position += offset;
            }

            return factor;
        }

        private static bool TryGetBounds(Transform model, out Bounds bounds)
        {
            bounds = default;
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return false;

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return true;
        }
    }
}
