namespace ChartroomAtSea
{
    // IDs and placement-space recipes match desktop brushes.mjs.
    internal sealed class Brush
    {
        public readonly string Id, Name, Group;
        public readonly int Strands;
        public readonly float Radius, Pitch, Jitter, Grain, Opacity;
        public readonly string Tip;
        public readonly float Spacing;
        public readonly bool Rotate;

        private Brush(string id, string name, string group, int strands, float radius, float pitch, float jitter, float grain, float opacity)
        {
            Id = id; Name = name; Group = group;
            Strands = strands; Radius = radius; Pitch = pitch; Jitter = jitter; Grain = grain; Opacity = opacity;
        }

        private Brush(string id, string name, string group, string tip, float spacing, float opacity, bool rotate)
        {
            Id = id; Name = name; Group = group; Tip = tip; Spacing = spacing; Opacity = opacity; Rotate = rotate;
        }

        public static readonly Brush[] All =
        {
            new Brush("fine", "Fine liner", "Ink", 1, 0.19f, 0f, 0f, 0f, 1f),
            new Brush("fountain", "Fountain pen", "Ink", 1, 0.48f, 0f, 0f, 0.035f, 1f),
            new Brush("calligraphy", "Calligraphy", "Ink", 1, 0.56f, 0f, 0f, 0f, 1f),
            new Brush("highlighter", "Highlighter", "Ink", 1, .675f, 0f, 0f, 0f, .32f),
            new Brush("mechanical", "Mechanical", "Pencil", 1, 0.14f, 0f, 0.04f, 0.12f, 0.73f),
            new Brush("sketch", "Hard sketch", "Pencil", 3, 0.087f, 0.145f, 0.13f, 0.57f, 0.68f),
            new Brush("graphite", "Soft graphite", "Pencil", 6, 0.12f, 0.15f, 0.17f, 0.55f, 0.65f),
            new Brush("charcoal", "Charcoal", "Pencil", "chalk", 0.13f, 0.64f, true),
            new Brush("round", "Round", "Paint", 1, 0.5f, 0f, 0f, 0f, 1f),
            new Brush("flat", "Flat", "Paint", 1, 0.55f, 0f, 0f, 0.06f, 0.92f),
            new Brush("bristle", "Dry bristle", "Paint", "bristle", 0.085f, 0.87f, false),
            new Brush("dry-ink", "Dry ink", "Paint", "bristles_compact_mini", 0.075f, 0.88f, false),
            new Brush("stipple", "Stippling", "Texture", "bristles_circle_medium", 0.35f, 1f, true),
            new Brush("sponge", "Sponge", "Texture", "chalk_sparse", 0.24f, 0.85f, true),
            new Brush("splatter", "Splatter", "Texture", "splat_dots", 0.72f, 1f, true),
            new Brush("rake", "Rough rake", "Texture", 4, 0.052f, 0.29f, 0.05f, 0.38f, 0.95f),
        };

        public static Brush Find(string id)
        {
            foreach (var brush in All) if (brush.Id == id) return brush;
            return null;
        }
    }
}
