using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Default exhaust puffs for a bus, built in code so it works without any extra asset.
    /// To use your own effect instead, put a Particle System on the Bus prefab and assign it to BusView's Exhaust field.
    /// </summary>
    public static class ExhaustSmoke
    {
        private static Material _material;

        public static ParticleSystem Create(Transform parent, Vector3 localPosition, Color color)
        {
            var go = new GameObject("Exhaust");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // emit backwards (-X)

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startColor = color;
            main.gravityModifier = -0.08f;                         // drifts up a little
            main.simulationSpace = ParticleSystemSimulationSpace.World; // puffs stay behind the moving bus
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = 35f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.05f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 2.6f));

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = GetMaterial();
            return ps;
        }

        /// <summary>Soft round puff on the always-included Sprites/Default shader (no extra assets needed).</summary>
        private static Material GetMaterial()
        {
            if (_material != null) return _material;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
                float a = Mathf.Clamp01(1f - d);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();

            _material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
            return _material;
        }
    }
}
