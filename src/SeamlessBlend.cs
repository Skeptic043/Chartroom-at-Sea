using System;

namespace ChartroomAtSea
{
    /// <summary>
    /// Variance-preserving 4-way raised-cosine periodic blend. Each half-shifted copy reaches zero weight and zero
    /// slope along its own border, removing tile seams while keeping painterly brushwork from flattening out.
    /// </summary>
    internal static class SeamlessBlend
    {
        public static void Apply(byte[] rgba, int size)
        {
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            if (size <= 1 || rgba.Length != size * size * 4) throw new ArgumentException("Invalid RGBA buffer size.");

            int count = size * size;
            int half = size / 2;

            // Copy source RGB so all four shifted samples read unmodified pixels.
            var src = new byte[rgba.Length];
            Buffer.BlockCopy(rgba, 0, src, 0, rgba.Length);

            double meanR = 0, meanG = 0, meanB = 0;
            for (int i = 0; i < count; i++)
            {
                int o = i * 4;
                meanR += src[o];
                meanG += src[o + 1];
                meanB += src[o + 2];
            }
            meanR /= count;
            meanG /= count;
            meanB /= count;

            var weights = new double[size];
            for (int i = 0; i < size; i++)
            {
                double t = (i + 0.5) / size;
                weights[i] = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * t);
            }

            for (int y = 0; y < size; y++)
            {
                double wy = weights[y];
                int yShift = (y + half) % size;
                int row0 = y * size;
                int row1 = yShift * size;

                for (int x = 0; x < size; x++)
                {
                    double wx = weights[x];
                    int xShift = (x + half) % size;

                    double w00 = wx * wy;
                    double w10 = (1.0 - wx) * wy;
                    double w01 = wx * (1.0 - wy);
                    double w11 = (1.0 - wx) * (1.0 - wy);
                    double inv = 1.0 / Math.Sqrt(w00 * w00 + w10 * w10 + w01 * w01 + w11 * w11);

                    int o00 = (row0 + x) * 4;
                    int o10 = (row0 + xShift) * 4;
                    int o01 = (row1 + x) * 4;
                    int o11 = (row1 + xShift) * 4;

                    rgba[o00] = BlendChannel(src[o00], src[o10], src[o01], src[o11], w00, w10, w01, w11, inv, meanR);
                    rgba[o00 + 1] = BlendChannel(src[o00 + 1], src[o10 + 1], src[o01 + 1], src[o11 + 1], w00, w10, w01, w11, inv, meanG);
                    rgba[o00 + 2] = BlendChannel(src[o00 + 2], src[o10 + 2], src[o01 + 2], src[o11 + 2], w00, w10, w01, w11, inv, meanB);
                    rgba[o00 + 3] = 255;
                }
            }
        }

        /// <summary>
        /// Enhances subtle painted contrast and adds soft multi-octave periodic watercolor mottling plus faint border
        /// pooling so even flatter map crops (such as Lagoon) read as painted sea charts rather than solid fills.
        /// Deterministic per seed and strictly periodic across edges.
        /// </summary>
        public static void ApplyWatercolorFinish(byte[] rgba, int size, int seed)
        {
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            if (size <= 1 || rgba.Length != size * size * 4) throw new ArgumentException("Invalid RGBA buffer size.");

            int count = size * size;
            double meanR = 0, meanG = 0, meanB = 0, meanLum = 0;
            for (int i = 0; i < count; i++)
            {
                int o = i * 4;
                double r = rgba[o], g = rgba[o + 1], b = rgba[o + 2];
                meanR += r;
                meanG += g;
                meanB += b;
                meanLum += 0.299 * r + 0.587 * g + 0.114 * b;
            }
            meanR /= count;
            meanG /= count;
            meanB /= count;
            meanLum /= count;

            double varLum = 0;
            for (int i = 0; i < count; i++)
            {
                int o = i * 4;
                double lum = 0.299 * rgba[o] + 0.587 * rgba[o + 1] + 0.114 * rgba[o + 2];
                double d = lum - meanLum;
                varLum += d * d;
            }
            double curStd = Math.Max(1.0, Math.Sqrt(varLum / count));
            double boost = Math.Min(2.4, Math.Max(1.0, 7.0 / curStd));

            double[] g1 = BuildNoiseGrid(4, seed);
            double[] g2 = BuildNoiseGrid(9, seed + 17);
            double[] g3 = BuildNoiseGrid(24, seed + 41);

            for (int y = 0; y < size; y++)
            {
                double ny = (double)y / size;
                double yy = (y + 0.5) / size * 2.0 - 1.0;
                double ay = Math.Abs(yy);
                int row = y * size;

                for (int x = 0; x < size; x++)
                {
                    double nx = (double)x / size;
                    double xx = (x + 0.5) / size * 2.0 - 1.0;
                    double edge = Math.Max(Math.Abs(xx), ay);
                    double pool = Clamp01((edge - 0.72) / 0.28);
                    double poolDark = pool * pool * 8.0;

                    double n1 = SamplePeriodicNoise(g1, 4, nx, ny) - 0.5;
                    double n2 = SamplePeriodicNoise(g2, 9, nx, ny) - 0.5;
                    double n3 = SamplePeriodicNoise(g3, 24, nx, ny) - 0.5;
                    double wash = n1 * 26.0 + n2 * 14.0 + n3 * 5.0 - poolDark;

                    int o = (row + x) * 4;
                    rgba[o] = ClampByte(meanR + (rgba[o] - meanR) * boost + wash);
                    rgba[o + 1] = ClampByte(meanG + (rgba[o + 1] - meanG) * boost + wash);
                    rgba[o + 2] = ClampByte(meanB + (rgba[o + 2] - meanB) * boost + wash);
                    rgba[o + 3] = 255;
                }
            }

            // Gently tame bright ocean washes (Aestrin, Al'Ankh) so sunlit charts stay rich instead of glowing near white.
            double outMeanR = 0, outMeanG = 0, outMeanB = 0, outMeanLum = 0;
            for (int i = 0; i < count; i++)
            {
                int o = i * 4;
                double r = rgba[o], g = rgba[o + 1], b = rgba[o + 2];
                outMeanR += r;
                outMeanG += g;
                outMeanB += b;
                outMeanLum += 0.299 * r + 0.587 * g + 0.114 * b;
            }
            outMeanR /= count;
            outMeanG /= count;
            outMeanB /= count;
            outMeanLum /= count;
            double tone = outMeanLum > 165.0 ? 0.85 : (outMeanLum > 135.0 ? 0.90 : 0.96);
            const double satBoost = 1.12;
            for (int i = 0; i < count; i++)
            {
                int o = i * 4;
                rgba[o] = ClampByte((outMeanR + (rgba[o] - outMeanR) * satBoost) * tone);
                rgba[o + 1] = ClampByte((outMeanG + (rgba[o + 1] - outMeanG) * satBoost) * tone);
                rgba[o + 2] = ClampByte((outMeanB + (rgba[o + 2] - outMeanB) * satBoost) * tone);
            }
        }

        /// <summary>
        /// Builds a ragged hand-painted cutout border: pixels outside the organic watercolor contour get alpha 0 (so
        /// Sailwind's actual paper mesh shows through with zero straight-line box), while pixels just inside soften
        /// slightly toward parchment and keep alpha 255 for real shadows under TransparentCutout.
        /// </summary>
        public static void ApplyWeatheredCutout(byte[] rgba, int size, int seed, byte paperR, byte paperG, byte paperB)
        {
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            if (size <= 1 || rgba.Length != size * size * 4) throw new ArgumentException("Invalid RGBA buffer size.");

            double[] g1 = BuildNoiseGrid(6, seed + 73);
            double[] g2 = BuildNoiseGrid(15, seed + 131);
            double[] g3 = BuildNoiseGrid(33, seed + 211);
            double[] g4 = BuildNoiseGrid(72, seed + 307);

            for (int y = 0; y < size; y++)
            {
                double ny = (double)y / size;
                double ay = Math.Abs((y + 0.5) / size * 2.0 - 1.0);
                double cy = Math.Max(0.0, ay - 0.72);
                int row = y * size;

                for (int x = 0; x < size; x++)
                {
                    double nx = (double)x / size;
                    double ax = Math.Abs((x + 0.5) / size * 2.0 - 1.0);
                    double cx = Math.Max(0.0, ax - 0.72);
                    double edge = Math.Max(ax, ay);
                    double baseDist = edge + 0.85 * (cx * cx + cy * cy);

                    double n1 = SamplePeriodicNoise(g1, 6, nx, ny) - 0.5;
                    double n2 = SamplePeriodicNoise(g2, 15, nx, ny) - 0.5;
                    double n3 = SamplePeriodicNoise(g3, 33, nx, ny) - 0.5;
                    double n4 = SamplePeriodicNoise(g4, 72, nx, ny) - 0.5;
                    double d = baseDist + n1 * 0.11 + n2 * 0.06 + n3 * 0.032 + n4 * 0.018;

                    double fade = Clamp01((d - 0.78) / 0.16);
                    fade = fade * fade * (3.0 - 2.0 * fade) * 0.62;

                    int o = (row + x) * 4;
                    rgba[o] = ClampByte(rgba[o] * (1.0 - fade) + paperR * fade);
                    rgba[o + 1] = ClampByte(rgba[o + 1] * (1.0 - fade) + paperG * fade);
                    rgba[o + 2] = ClampByte(rgba[o + 2] * (1.0 - fade) + paperB * fade);
                    rgba[o + 3] = (d < 0.925 && edge < 0.985) ? (byte)255 : (byte)0;
                }
            }
        }

        /// <summary>Bilinearly upscales an RGBA buffer into a larger square buffer (used for crisp cutout edges).</summary>
        public static byte[] UpscaleBilinear(byte[] src, int srcSize, int dstSize)
        {
            if (src == null) throw new ArgumentNullException(nameof(src));
            if (srcSize <= 1 || dstSize <= 1 || src.Length != srcSize * srcSize * 4) throw new ArgumentException("Invalid RGBA buffer size.");

            var dst = new byte[dstSize * dstSize * 4];
            double scale = (double)(srcSize - 1) / (dstSize - 1);
            for (int y = 0; y < dstSize; y++)
            {
                double sy = y * scale;
                int y0 = (int)Math.Floor(sy);
                int y1 = Math.Min(y0 + 1, srcSize - 1);
                double fy = sy - y0;
                int row0 = y0 * srcSize;
                int row1 = y1 * srcSize;
                int dRow = y * dstSize;

                for (int x = 0; x < dstSize; x++)
                {
                    double sx = x * scale;
                    int x0 = (int)Math.Floor(sx);
                    int x1 = Math.Min(x0 + 1, srcSize - 1);
                    double fx = sx - x0;

                    int o00 = (row0 + x0) * 4;
                    int o10 = (row0 + x1) * 4;
                    int o01 = (row1 + x0) * 4;
                    int o11 = (row1 + x1) * 4;
                    int dO = (dRow + x) * 4;

                    for (int c = 0; c < 4; c++)
                    {
                        double top = src[o00 + c] * (1.0 - fx) + src[o10 + c] * fx;
                        double bot = src[o01 + c] * (1.0 - fx) + src[o11 + c] * fx;
                        dst[dO + c] = ClampByte(top * (1.0 - fy) + bot * fy);
                    }
                }
            }
            return dst;
        }

        private static double[] BuildNoiseGrid(int grid, int seed)
        {
            var data = new double[grid * grid];
            uint state = (uint)(seed * 747796405 + 2891336453);
            for (int i = 0; i < data.Length; i++)
            {
                state = state * 1664525u + 1013904223u;
                data[i] = ((state >> 8) & 0xFFFFFFu) / 16777216.0;
            }
            return data;
        }

        private static double SamplePeriodicNoise(double[] data, int grid, double u, double v)
        {
            double gy = v * grid;
            double gx = u * grid;
            int y0 = (int)Math.Floor(gy) % grid;
            int x0 = (int)Math.Floor(gx) % grid;
            int y1 = (y0 + 1) % grid;
            int x1 = (x0 + 1) % grid;
            double fy = gy - Math.Floor(gy);
            double fx = gx - Math.Floor(gx);
            double sy = fy * fy * (3.0 - 2.0 * fy);
            double sx = fx * fx * (3.0 - 2.0 * fx);
            double c00 = data[y0 * grid + x0];
            double c10 = data[y0 * grid + x1];
            double c01 = data[y1 * grid + x0];
            double c11 = data[y1 * grid + x1];
            return (c00 * (1.0 - sx) + c10 * sx) * (1.0 - sy) + (c01 * (1.0 - sx) + c11 * sx) * sy;
        }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        private static byte ClampByte(double value)
        {
            if (value <= 0) return 0;
            if (value >= 255) return 255;
            return (byte)Math.Round(value);
        }

        private static byte BlendChannel(byte a00, byte a10, byte a01, byte a11,
            double w00, double w10, double w01, double w11, double inv, double mean)
        {
            double mixed = w00 * (a00 - mean) + w10 * (a10 - mean) + w01 * (a01 - mean) + w11 * (a11 - mean);
            return ClampByte(mean + mixed * inv);
        }
    }
}
