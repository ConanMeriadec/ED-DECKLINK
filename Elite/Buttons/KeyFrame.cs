using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Elite.Buttons
{
    /// <summary>
    /// Cadre commun de toutes les touches dessinées par le plugin : angles coupés à 45° (touche de clavier),
    /// cadre de 2 px (extérieur 30 %, intérieur 55 % de la couleur de la touche), coins noirs.
    /// Mêmes valeurs que les icônes PNG des touches d'action.
    /// </summary>
    public static class KeyFrame
    {
        private static readonly Color Background = Color.FromArgb(10, 10, 10);

        private const float Chamfer = 11f; // en unités d'une image de 120 px

        private static PointF[] Octagon(float d, float u)
        {
            var cd = Chamfer - 0.586f * (d - 2f);
            var lo = d;
            var hi = 120f - d;

            return new[]
            {
                new PointF((lo + cd) * u, lo * u), new PointF((hi - cd) * u, lo * u), new PointF(hi * u, (lo + cd) * u), new PointF(hi * u, (hi - cd) * u),
                new PointF((hi - cd) * u, hi * u), new PointF((lo + cd) * u, hi * u), new PointF(lo * u, (hi - cd) * u), new PointF(lo * u, (lo + cd) * u)
            };
        }

        private static Color Mix(Color accent, double level)
        {
            return Color.FromArgb(
                (int) Math.Round(Background.R + (accent.R - Background.R) * level),
                (int) Math.Round(Background.G + (accent.G - Background.G) * level),
                (int) Math.Round(Background.B + (accent.B - Background.B) * level));
        }

        /// <summary>À appeler en premier : efface l'image, remplit le fond et trace le cadre.</summary>
        public static void Draw(Graphics graphics, float u, Color accent)
        {
            graphics.Clear(Color.Black);

            using (var fill = new SolidBrush(Background))
            {
                graphics.FillPolygon(fill, Octagon(2f, u));
            }

            using (var outer = new Pen(Mix(accent, 0.30), 1f * u) { LineJoin = LineJoin.Miter })
            using (var inner = new Pen(Mix(accent, 0.55), 1f * u) { LineJoin = LineJoin.Miter })
            {
                graphics.DrawPolygon(outer, Octagon(2.5f, u));
                graphics.DrawPolygon(inner, Octagon(3.5f, u));
            }
        }
        // Texte dessiné comme le trait des icônes PNG : cœur de 3 px environ à 95 % de la couleur de la touche,
        // avec la même lueur douce autour (mesuré sur les icônes harmonisées : cœur 3 à 5 px, lueur sur 3 à 4 px).
        public static void DrawText(Graphics graphics, string text, Font font, Color color, RectangleF rect, StringFormat format)
        {
            using (var path = new GraphicsPath())
            {
                path.AddString(text, font.FontFamily, (int) font.Style, font.Size, rect, format);
                FillGlow(graphics, path, font.Size, color);
            }
        }

        public static void DrawText(Graphics graphics, string text, Font font, Color color, float centerX, float centerY, StringFormat format)
        {
            using (var path = new GraphicsPath())
            {
                path.AddString(text, font.FontFamily, (int) font.Style, font.Size, new PointF(centerX, centerY), format);
                FillGlow(graphics, path, font.Size, color);
            }
        }

        private static void FillGlow(Graphics graphics, GraphicsPath path, float size, Color color)
        {
            var old = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            var core = Mix(color, 0.95);
            var extra = Math.Max(0f, Math.Min(3.2f, 0.3f * size) - 0.155f * size); // épaisseur à ajouter pour atteindre un trait de 3 px (moins pour les petits textes)
            var k = Math.Min(1f, size / 20f); // lueur réduite pour les petits textes

            foreach (var layer in new[] { new[] { 7f, 28f }, new[] { 4.5f, 55f }, new[] { 2.2f, 100f } })
            {
                using (var pen = new Pen(Color.FromArgb((int) layer[1], color), extra + layer[0] * k) { LineJoin = LineJoin.Round })
                {
                    graphics.DrawPath(pen, path);
                }
            }

            using (var pen = new Pen(core, Math.Max(0.01f, extra)) { LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(core))
            {
                graphics.FillPath(brush, path);
                if (extra > 0.05f) graphics.DrawPath(pen, path);
            }

            graphics.SmoothingMode = old;
        }
    }
}
