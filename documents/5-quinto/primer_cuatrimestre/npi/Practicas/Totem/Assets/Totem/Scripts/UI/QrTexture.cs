using UnityEngine;

namespace Totem
{
    /// <summary>Pasa la matriz de <see cref="QrEncoder"/> a una textura nítida (sin suavizado).</summary>
    public static class QrTexture
    {
        public static Texture2D Create(string text, int quietZone = 4)
        {
            bool[,] m = QrEncoder.Encode(text);
            int n = m.GetLength(0);
            int size = n + quietZone * 2;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            var dark = new Color32(10, 18, 38, 255);
            var light = new Color32(255, 255, 255, 255);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int r = n - 1 - (y - quietZone); // La fila 0 del QR va arriba; la textura empieza abajo.
                    int c = x - quietZone;
                    bool on = r >= 0 && r < n && c >= 0 && c < n && m[r, c];
                    px[y * size + x] = on ? dark : light;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
