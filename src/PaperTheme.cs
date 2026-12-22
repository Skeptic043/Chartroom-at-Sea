using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChartroomAtSea
{
    /// <summary>
    /// Owns the sea chart's paper finish, configurable parchment tint, and lazy one-shot ocean background textures.
    /// Source ocean textures are read from the player's own loaded vanilla map prefabs (116–119) before mods such as
    /// Scrambled Seas swap them in OnLoad; nothing is copied into the mod package, and nothing runs until a player
    /// selects an ocean background.
    /// </summary>
    internal static class PaperTheme
    {
        public const string DefaultBackground = "Paper";
        public static readonly string[] Backgrounds = { "Aestrin", "Al'Ankh", "Emerald", "Lagoon", "Paper" };

        private sealed class OceanSpec
        {
            public readonly int PrefabIndex;
            public readonly int Seed;
            // Normalized crop rectangle in Unity bottom-left UV space (x, y, size).
            public readonly float U, V, Span;

            public OceanSpec(int prefabIndex, int seed, float u, float v, float span)
            {
                PrefabIndex = prefabIndex;
                Seed = seed;
                U = u;
                V = v;
                Span = span;
            }
        }

        // Open-water squares verified free of islands, labels, halos and torn edges.
        private static readonly Dictionary<string, OceanSpec> Specs = new Dictionary<string, OceanSpec>
        {
            ["Al'Ankh"] = new OceanSpec(116, 101, 0.2617f, 0.2656f, 0.2734f),
            ["Emerald"] = new OceanSpec(117, 132, 0.4883f, 0.7070f, 0.1992f),
            ["Aestrin"] = new OceanSpec(118, 163, 0.0938f, 0.5742f, 0.2227f),
            ["Lagoon"] = new OceanSpec(119, 194, 0.4141f, 0.5078f, 0.1523f),
        };

        private sealed class OceanPair
        {
            public Texture2D Open;
            public Texture2D Closed;
        }

        private const int TileSize = 256;
        private const int ClosedTileSize = 512;
        // Soft edge-feather target matching Sailwind's paper rim under daylight.
        private const byte PaperR = 210, PaperG = 184, PaperB = 168;

        private static readonly Dictionary<string, Texture> SourceTextures = new Dictionary<string, Texture>();
        private static readonly Dictionary<string, OceanPair> CachedTiles = new Dictionary<string, OceanPair>();
        private static readonly HashSet<string> WarnedMissing = new HashSet<string>();

        private static Material paperMaterial;
        private static Color paperBaseColor = Color.white;
        private static Material oceanMaterial;

        public static string Background = DefaultBackground;
        public static Color ParchmentTint = Color.white;

        public static bool HasBackground => !string.IsNullOrEmpty(Background) && Background != DefaultBackground && GetOceanPair(Background) != null;

        public static Texture2D ActiveOceanTexture =>
            string.IsNullOrEmpty(Background) || Background == DefaultBackground ? null : GetOceanPair(Background)?.Open;

        public static Color ParchmentTintOpaque => new Color(ParchmentTint.r, ParchmentTint.g, ParchmentTint.b, 1f);

        /// <summary>
        /// Captures references to Sailwind's original map textures during PrefabsDirectory.Start, before
        /// ShipItemFoldable.OnLoad lets other mods replace them with blank paper. Performs no GPU or pixel work.
        /// </summary>
        public static void CaptureSources(PrefabsDirectory directory)
        {
            if (directory == null || directory.directory == null) return;
            foreach (var pair in Specs)
            {
                int index = pair.Value.PrefabIndex;
                if (directory.directory.Length <= index) continue;
                var prefab = directory.directory[index];
                if (!prefab) continue;
                var quad = prefab.transform.Find("Quad");
                var tex = quad ? quad.GetComponent<Renderer>()?.sharedMaterial?.mainTexture : null;
                if (tex) SourceTextures[pair.Key] = tex;
            }
        }

        /// <summary>
        /// Returns a mod-owned matte copy of Sailwind's shared item-atlas material so tinting a sea chart never
        /// alters crates, barrels, food, or vanilla maps.
        /// </summary>
        public static Material GetPaperMaterial(Material sharedSource)
        {
            if (paperMaterial) return paperMaterial;
            if (!sharedSource) return null;
            paperBaseColor = sharedSource.color;
            paperMaterial = new Material(sharedSource)
            {
                name = "Chartroom at Sea paper",
                hideFlags = HideFlags.HideAndDontSave
            };
            SetMatte(paperMaterial);
            paperMaterial.color = MultiplyOpaque(paperBaseColor, ParchmentTint);
            return paperMaterial;
        }

        /// <summary>
        /// Returns the shared opaque matte material used for the sea chart's ocean backing quad.
        /// Opaque queue lets the backing receive Sailwind's shadows without ambient-occlusion blotching.
        /// </summary>
        public static Material GetOceanMaterial(Material sharedSource)
        {
            if (oceanMaterial)
            {
                UpdateOceanMaterial();
                return oceanMaterial;
            }
            if (!sharedSource) return null;
            oceanMaterial = new Material(sharedSource)
            {
                name = "Chartroom at Sea ocean background",
                hideFlags = HideFlags.HideAndDontSave
            };
            SetMatte(oceanMaterial);
            // Match Sailwind's own map item material (TransparentCutout) so the ragged watercolor border lets the
            // actual parchment mesh show through with zero straight-line box while keeping real shadows inside.
            oceanMaterial.SetFloat("_Mode", 1f);
            oceanMaterial.SetFloat("_Cutoff", 0.5f);
            oceanMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            oceanMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            oceanMaterial.SetInt("_ZWrite", 1);
            oceanMaterial.EnableKeyword("_ALPHATEST_ON");
            oceanMaterial.DisableKeyword("_ALPHABLEND_ON");
            oceanMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            oceanMaterial.DisableKeyword("_EMISSION");
            oceanMaterial.SetOverrideTag("RenderType", "TransparentCutout");
            oceanMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            oceanMaterial.mainTextureScale = Vector2.one;
            oceanMaterial.mainTextureOffset = Vector2.zero;
            UpdateOceanMaterial();
            return oceanMaterial;
        }

        /// <summary>Applies live config changes to the paper material, ocean backing, and open-chart fills.</summary>
        public static void Apply()
        {
            ChartRenderer.ParchmentColor = new Color(ParchmentTint.r, ParchmentTint.g, ParchmentTint.b, 1f);
            if (!paperMaterial && !oceanMaterial) return;
            if (paperMaterial) paperMaterial.color = MultiplyOpaque(paperBaseColor, ParchmentTint);
            UpdateOceanMaterial();
            foreach (var parchment in UnityEngine.Object.FindObjectsOfType<ChartParchment>())
                parchment.UpdateBackground();
            Plugin.RedrawAllParchments();
        }

        private static void UpdateOceanMaterial()
        {
            if (!oceanMaterial) return;
            oceanMaterial.color = new Color(ParchmentTint.r, ParchmentTint.g, ParchmentTint.b, 1f);
            oceanMaterial.mainTexture = Background == DefaultBackground ? null : GetOceanPair(Background)?.Closed;
        }

        private static OceanPair GetOceanPair(string name)
        {
            if (string.IsNullOrEmpty(name) || name == DefaultBackground) return null;
            if (CachedTiles.TryGetValue(name, out var cached) && cached != null && cached.Open && cached.Closed) return cached;
            if (!Specs.TryGetValue(name, out var spec)) return null;
            if (!SourceTextures.TryGetValue(name, out var source) || !source)
            {
                if (WarnedMissing.Add(name))
                    Plugin.Log.LogWarning("Could not find Sailwind's " + name + " map texture for the chart background; using plain paper.");
                return null;
            }
            var pair = BuildOceanPair(name, source, spec);
            if (pair != null) CachedTiles[name] = pair;
            return pair;
        }

        private static OceanPair BuildOceanPair(string name, Texture source, OceanSpec spec)
        {
            RenderTexture rt = null;
            RenderTexture prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(TileSize, TileSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.filterMode = FilterMode.Bilinear;
                rt.wrapMode = TextureWrapMode.Clamp;
                // Extract the clean open-water crop on the GPU so unreadable source textures work cleanly.
                Graphics.Blit(source, rt, new Vector2(spec.Span, spec.Span), new Vector2(spec.U, spec.V));
                RenderTexture.active = rt;
                var openTex = new Texture2D(TileSize, TileSize, TextureFormat.RGBA32, true, false)
                {
                    name = "Chartroom at Sea ocean " + name,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 4,
                    hideFlags = HideFlags.HideAndDontSave
                };
                openTex.ReadPixels(new Rect(0, 0, TileSize, TileSize), 0, 0, false);
                var raw = openTex.GetPixels32();
                var openBytes = new byte[raw.Length * 4];
                for (int i = 0; i < raw.Length; i++)
                {
                    int o = i * 4;
                    openBytes[o] = raw[i].r;
                    openBytes[o + 1] = raw[i].g;
                    openBytes[o + 2] = raw[i].b;
                    openBytes[o + 3] = 255;
                }
                SeamlessBlend.Apply(openBytes, TileSize);
                SeamlessBlend.ApplyWatercolorFinish(openBytes, TileSize, spec.Seed);

                var closedBytes = SeamlessBlend.UpscaleBilinear(openBytes, TileSize, ClosedTileSize);
                SeamlessBlend.ApplyWeatheredCutout(closedBytes, ClosedTileSize, spec.Seed, PaperR, PaperG, PaperB);

                WritePixels(openTex, raw, openBytes);
                var closedTex = new Texture2D(ClosedTileSize, ClosedTileSize, TextureFormat.RGBA32, true, false)
                {
                    name = "Chartroom at Sea ocean closed " + name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 4,
                    hideFlags = HideFlags.HideAndDontSave
                };
                WritePixels(closedTex, new Color32[ClosedTileSize * ClosedTileSize], closedBytes);
                return new OceanPair { Open = openTex, Closed = closedTex };
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Could not build the " + name + " chart background (" + error.Message + "); using plain paper.");
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt) RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void WritePixels(Texture2D target, Color32[] buffer, byte[] rgba)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                int o = i * 4;
                buffer[i] = new Color32(rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]);
            }
            target.SetPixels32(buffer);
            target.Apply(true, true);
        }

        private static void SetMatte(Material mat)
        {
            mat.SetFloat("_Glossiness", 0f);
            mat.SetFloat("_GlossMapScale", 0f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.SetFloat("_GlossyReflections", 0f);
        }

        private static Color MultiplyOpaque(Color a, Color b) =>
            new Color(a.r * b.r, a.g * b.g, a.b * b.b, 1f);
    }
}
