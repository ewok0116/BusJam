using UnityEngine;

namespace BusJam.Game.Presentation.Views
{
    /// <summary>
    /// Flyweight: objects keep sharing their material; per-object colour goes through a
    /// MaterialPropertyBlock (multiplies the texture with _Color in the Standard shader)
    /// instead of creating one material instance per object.
    /// </summary>
    public static class ColorPainter
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock _block;

        public static void Paint(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            _block ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(_block);
            _block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(_block);
        }

        public static void Paint(Renderer[] renderers, Color color)
        {
            if (renderers == null) return;
            foreach (var r in renderers) Paint(r, color);
        }
    }
}
