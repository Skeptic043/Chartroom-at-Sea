using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace ChartroomAtSea
{
    /// <summary>
    /// Decodes BMP and GIF images in pure C# (cross-platform, zero extra DLLs) and falls back to Windows Imaging
    /// Component (WIC, built into Windows) for WebP. Output is bottom-to-top RGBA32 ready for Texture2D.LoadRawTextureData.
    /// </summary>
    internal static class ImageDecoder
    {
        public static bool IsSupportedExtension(string path)
        {
            string ext = Path.GetExtension(path);
            return ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".webp", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".gif", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase);
        }

        public static List<string> ParseFolders(string setting)
        {
            var folders = new List<string>();
            if (string.IsNullOrEmpty(setting)) return folders;
            foreach (string part in setting.Split('|'))
            {
                string folder = part.Trim().Trim('"').Trim();
                if (folder.Length > 0 && !folders.Exists(existing => string.Equals(existing, folder, StringComparison.OrdinalIgnoreCase)))
                    folders.Add(folder);
            }
            return folders;
        }

        public static string[] CollectImages(string folderSetting)
        {
            var folders = ParseFolders(folderSetting);
            if (folders.Count == 0) return Array.Empty<string>();
            var files = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<string>();
            for (int i = folders.Count - 1; i >= 0; i--)
                if (Directory.Exists(folders[i])) stack.Push(folders[i]);
            while (stack.Count > 0)
            {
                string dir = stack.Pop();
                try
                {
                    foreach (string file in Directory.GetFiles(dir))
                        if (IsSupportedExtension(file) && seen.Add(file)) files.Add(file);
                    foreach (string sub in Directory.GetDirectories(dir))
                        stack.Push(sub);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException) { }
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files.ToArray();
        }

        public static bool IsPng(byte[] b) =>
            b != null && b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47
            && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A;

        public static bool IsJpeg(byte[] b) =>
            b != null && b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8;

        public static bool IsGif(byte[] b) =>
            b != null && b.Length >= 6 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8'
            && (b[4] == '7' || b[4] == '9') && b[5] == 'a';

        public static bool IsBmp(byte[] b) =>
            b != null && b.Length >= 26 && b[0] == 'B' && b[1] == 'M';

        public static bool IsWebP(byte[] b) =>
            b != null && b.Length >= 25
            && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
            && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P';

        public static bool TryDecodeRgba(byte[] bytes, out byte[] rgbaBottomUp, out int width, out int height)
        {
            rgbaBottomUp = null;
            width = 0;
            height = 0;
            if (IsBmp(bytes)) return TryDecodeBmp(bytes, out rgbaBottomUp, out width, out height);
            if (IsGif(bytes)) return TryDecodeGif(bytes, out rgbaBottomUp, out width, out height);
            if (IsWebP(bytes)) return WicDecoder.TryDecode(bytes, out rgbaBottomUp, out width, out height);
            return false;
        }

        // --- Pure-C# BMP decoder (1, 4, 8, 24, 32 bpp; BI_RGB and BI_BITFIELDS; bottom-up and top-down)

        private static ushort U16(byte[] b, int o) => (ushort)(b[o] | (b[o + 1] << 8));
        private static uint U32(byte[] b, int o) => (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
        private static int I32(byte[] b, int o) => (int)U32(b, o);

        public static bool TryDecodeBmp(byte[] b, out byte[] rgba, out int width, out int height)
        {
            rgba = null;
            width = 0;
            height = 0;
            if (!IsBmp(b) || b.Length < 26) return false;
            int dataOffset = (int)U32(b, 10);
            int dibSize = (int)U32(b, 14);
            if (dataOffset < 14 + dibSize || dataOffset >= b.Length) return false;

            int bpp, compression = 0, colorsUsed = 0;
            bool topDown = false;
            int paletteEntrySize = 4;
            if (dibSize == 12)
            {
                if (b.Length < 26) return false;
                width = U16(b, 18);
                height = U16(b, 20);
                bpp = U16(b, 24);
                paletteEntrySize = 3;
            }
            else if (dibSize >= 40)
            {
                if (b.Length < 14 + dibSize) return false;
                width = I32(b, 18);
                int rawHeight = I32(b, 22);
                topDown = rawHeight < 0;
                height = rawHeight == int.MinValue ? 0 : Math.Abs(rawHeight);
                bpp = U16(b, 28);
                compression = (int)U32(b, 30);
                colorsUsed = (int)U32(b, 46);
            }
            else return false;

            if (width <= 0 || height <= 0 || width > 8192 || height > 8192 || (long)width * height > 16777216) return false;
            if (compression != 0 && !(compression == 3 && (bpp == 16 || bpp == 32))) return false;
            if (bpp != 1 && bpp != 4 && bpp != 8 && bpp != 24 && bpp != 32) return false;

            uint rMask = 0x00FF0000, gMask = 0x0000FF00, bMask = 0x000000FF, aMask = 0xFF000000;
            if (compression == 3)
            {
                int maskOffset = dibSize >= 52 ? 54 : 14 + dibSize;
                if (maskOffset + 12 > b.Length) return false;
                rMask = U32(b, maskOffset);
                gMask = U32(b, maskOffset + 4);
                bMask = U32(b, maskOffset + 8);
                aMask = dibSize >= 56 && maskOffset + 16 <= b.Length ? U32(b, maskOffset + 12) : 0;
            }

            byte[] palette = null;
            if (bpp <= 8)
            {
                int count = colorsUsed > 0 ? colorsUsed : (1 << bpp);
                int palOffset = 14 + dibSize;
                if (palOffset + count * paletteEntrySize > dataOffset) return false;
                palette = new byte[count * 4];
                for (int i = 0; i < count; i++)
                {
                    int src = palOffset + i * paletteEntrySize;
                    palette[i * 4 + 0] = b[src + 2];
                    palette[i * 4 + 1] = b[src + 1];
                    palette[i * 4 + 2] = b[src + 0];
                    palette[i * 4 + 3] = 255;
                }
            }

            int rowStride = (int)(((long)width * bpp + 31) / 32) * 4;
            if ((long)dataOffset + (long)rowStride * height > b.Length) return false;

            rgba = new byte[width * height * 4];
            bool anyAlpha = false;
            for (int y = 0; y < height; y++)
            {
                int srcRow = dataOffset + (topDown ? (height - 1 - y) : y) * rowStride;
                int dstRow = y * width * 4;
                if (bpp == 24)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int s = srcRow + x * 3, d = dstRow + x * 4;
                        rgba[d + 0] = b[s + 2];
                        rgba[d + 1] = b[s + 1];
                        rgba[d + 2] = b[s + 0];
                        rgba[d + 3] = 255;
                    }
                }
                else if (bpp == 32)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int s = srcRow + x * 4, d = dstRow + x * 4;
                        if (compression == 3)
                        {
                            uint px = U32(b, s);
                            rgba[d + 0] = ExtractMask(px, rMask);
                            rgba[d + 1] = ExtractMask(px, gMask);
                            rgba[d + 2] = ExtractMask(px, bMask);
                            byte a = aMask != 0 ? ExtractMask(px, aMask) : (byte)255;
                            rgba[d + 3] = a;
                            if (a != 0) anyAlpha = true;
                        }
                        else
                        {
                            rgba[d + 0] = b[s + 2];
                            rgba[d + 1] = b[s + 1];
                            rgba[d + 2] = b[s + 0];
                            byte a = b[s + 3];
                            rgba[d + 3] = a;
                            if (a != 0) anyAlpha = true;
                        }
                    }
                }
                else
                {
                    int maxColor = palette.Length / 4;
                    for (int x = 0; x < width; x++)
                    {
                        int index;
                        if (bpp == 8) index = b[srcRow + x];
                        else if (bpp == 4) index = (b[srcRow + (x >> 1)] >> ((x & 1) == 0 ? 4 : 0)) & 0xF;
                        else index = (b[srcRow + (x >> 3)] >> (7 - (x & 7))) & 1;
                        if (index >= maxColor) index = 0;
                        int d = dstRow + x * 4, p = index * 4;
                        rgba[d + 0] = palette[p + 0];
                        rgba[d + 1] = palette[p + 1];
                        rgba[d + 2] = palette[p + 2];
                        rgba[d + 3] = 255;
                    }
                }
            }
            // Classic 32-bit XRGB BMPs leave every alpha byte at 0; treat them as opaque.
            if (bpp == 32 && !anyAlpha)
                for (int i = 3; i < rgba.Length; i += 4) rgba[i] = 255;
            return true;
        }

        private static byte ExtractMask(uint pixel, uint mask)
        {
            if (mask == 0) return 0;
            uint v = pixel & mask;
            int shift = 0;
            while ((mask & 1) == 0) { mask >>= 1; v >>= 1; shift++; }
            return mask == 255 ? (byte)v : (byte)(v * 255 / mask);
        }

        // --- Pure-C# GIF87a/GIF89a first-frame decoder

        public static bool TryDecodeGif(byte[] b, out byte[] rgba, out int width, out int height)
        {
            rgba = null;
            width = 0;
            height = 0;
            if (!IsGif(b) || b.Length < 13) return false;
            width = U16(b, 6);
            height = U16(b, 8);
            if (width <= 0 || height <= 0 || width > 8192 || height > 8192 || (long)width * height > 16777216) return false;

            byte packed = b[10];
            int pos = 13;
            byte[] gct = null;
            if ((packed & 0x80) != 0)
            {
                int size = 3 * (1 << ((packed & 0x07) + 1));
                if (pos + size > b.Length) return false;
                gct = new byte[size];
                Buffer.BlockCopy(b, pos, gct, 0, size);
                pos += size;
            }

            int transparent = -1;
            while (pos < b.Length)
            {
                byte block = b[pos++];
                if (block == 0x3B) return false; // trailer before any image
                if (block == 0x21) // extension
                {
                    if (pos >= b.Length) return false;
                    byte label = b[pos++];
                    if (label == 0xF9 && pos + 5 <= b.Length && b[pos] == 4)
                    {
                        byte flags = b[pos + 1];
                        transparent = (flags & 1) != 0 ? b[pos + 4] : -1;
                    }
                    while (pos < b.Length)
                    {
                        int sub = b[pos++];
                        if (sub == 0) break;
                        pos += sub;
                    }
                    continue;
                }
                if (block != 0x2C) continue;
                if (pos + 9 > b.Length) return false;
                int left = U16(b, pos), top = U16(b, pos + 2), iw = U16(b, pos + 4), ih = U16(b, pos + 6);
                byte ipacked = b[pos + 8];
                pos += 9;
                if (iw <= 0 || ih <= 0) return false;

                byte[] ct = gct;
                if ((ipacked & 0x80) != 0)
                {
                    int size = 3 * (1 << ((ipacked & 0x07) + 1));
                    if (pos + size > b.Length) return false;
                    ct = new byte[size];
                    Buffer.BlockCopy(b, pos, ct, 0, size);
                    pos += size;
                }
                if (ct == null || pos >= b.Length) return false;

                int minCodeSize = b[pos++];
                if (minCodeSize < 2 || minCodeSize > 8) return false;
                var data = new List<byte>();
                while (pos < b.Length)
                {
                    int sub = b[pos++];
                    if (sub == 0) break;
                    if (pos + sub > b.Length) return false;
                    for (int i = 0; i < sub; i++) data.Add(b[pos + i]);
                    pos += sub;
                }

                byte[] indices = LzwDecode(data, minCodeSize, iw * ih);
                if (indices == null) return false;

                rgba = new byte[width * height * 4];
                bool interlaced = (ipacked & 0x40) != 0;
                int[] passStart = { 0, 4, 2, 1 }, passStep = { 8, 8, 4, 2 };
                int srcIndex = 0;
                int passes = interlaced ? 4 : 1;
                for (int pass = 0; pass < passes; pass++)
                {
                    int yStart = interlaced ? passStart[pass] : 0;
                    int yStep = interlaced ? passStep[pass] : 1;
                    for (int iy = yStart; iy < ih; iy += yStep)
                    {
                        int dy = top + iy;
                        for (int ix = 0; ix < iw; ix++)
                        {
                            if (srcIndex >= indices.Length) break;
                            int colorIndex = indices[srcIndex++];
                            int dx = left + ix;
                            if (dx < 0 || dx >= width || dy < 0 || dy >= height) continue;
                            if (colorIndex == transparent) continue;
                            if (colorIndex * 3 + 2 >= ct.Length) continue;
                            // Flip vertically for Unity bottom-to-top Texture2D layout.
                            int dst = ((height - 1 - dy) * width + dx) * 4;
                            rgba[dst + 0] = ct[colorIndex * 3 + 0];
                            rgba[dst + 1] = ct[colorIndex * 3 + 1];
                            rgba[dst + 2] = ct[colorIndex * 3 + 2];
                            rgba[dst + 3] = 255;
                        }
                    }
                }
                return true;
            }
            return false;
        }

        private static byte[] LzwDecode(List<byte> data, int minCodeSize, int pixelCount)
        {
            int clearCode = 1 << minCodeSize;
            int eoiCode = clearCode + 1;
            int codeSize = minCodeSize + 1;
            int nextCode = eoiCode + 1;
            int codeMask = (1 << codeSize) - 1;

            var prefix = new int[4096];
            var suffix = new byte[4096];
            var stack = new byte[4096];
            for (int i = 0; i < clearCode; i++) suffix[i] = (byte)i;

            var output = new byte[pixelCount];
            int outPos = 0, bitBuf = 0, bitCount = 0, bytePos = 0;
            int oldCode = -1, firstChar = 0;

            while (outPos < pixelCount)
            {
                while (bitCount < codeSize)
                {
                    if (bytePos >= data.Count) return output;
                    bitBuf |= data[bytePos++] << bitCount;
                    bitCount += 8;
                }
                int code = bitBuf & codeMask;
                bitBuf >>= codeSize;
                bitCount -= codeSize;

                if (code == clearCode)
                {
                    codeSize = minCodeSize + 1;
                    nextCode = eoiCode + 1;
                    codeMask = (1 << codeSize) - 1;
                    oldCode = -1;
                    continue;
                }
                if (code == eoiCode) break;

                if (oldCode == -1)
                {
                    if (code >= clearCode) return null;
                    output[outPos++] = (byte)code;
                    oldCode = code;
                    firstChar = code;
                    continue;
                }

                int inCode = code;
                int top = 0;
                if (code >= nextCode)
                {
                    if (code > nextCode) return null;
                    stack[top++] = (byte)firstChar;
                    code = oldCode;
                }
                while (code >= clearCode)
                {
                    if (top >= 4096) return null;
                    stack[top++] = suffix[code];
                    code = prefix[code];
                }
                firstChar = suffix[code];
                stack[top++] = (byte)firstChar;

                for (int i = top - 1; i >= 0 && outPos < pixelCount; i--)
                    output[outPos++] = stack[i];

                if (nextCode < 4096)
                {
                    prefix[nextCode] = oldCode;
                    suffix[nextCode] = (byte)firstChar;
                    nextCode++;
                    if (nextCode > codeMask && codeSize < 12)
                    {
                        codeSize++;
                        codeMask = (1 << codeSize) - 1;
                    }
                }
                oldCode = inCode;
            }
            return output;
        }
    }

    /// <summary>
    /// Zero-DLL WebP decoder backed by Windows Imaging Component (built into Windows 10/11).
    /// Fails cleanly on systems without WIC WebP codec support (such as Linux/Proton).
    /// </summary>
    internal static class WicDecoder
    {
        private static readonly Guid ClsidWicImagingFactory = new Guid("CACAF262-9370-4615-A13B-9F5539DA4C0A");
        private static readonly Guid IidWicImagingFactory = new Guid("EC5EC8A9-C395-4314-9C77-54D7A935FF70");
        private static Guid PixelFormat32bppRgba = new Guid("F5C7AD2D-6A8D-43DD-A7A8-A29935261AE9");

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);

        [DllImport("ole32.dll")]
        private static extern int CreateStreamOnHGlobal(IntPtr hGlobal, bool fDeleteOnRelease, out IStream ppstm);

        [ComImport, Guid("EC5EC8A9-C395-4314-9C77-54D7A935FF70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IWICImagingFactory
        {
            [PreserveSig] int CreateDecoderFromFilename([MarshalAs(UnmanagedType.LPWStr)] string wzFilename, IntPtr pguidVendor, uint dwDesiredAccess, uint metadataOptions, out IWICBitmapDecoder ppIDecoder);
            [PreserveSig] int CreateDecoderFromStream(IStream pIStream, IntPtr pguidVendor, uint metadataOptions, out IWICBitmapDecoder ppIDecoder);
            [PreserveSig] int CreateDecoderFromFileHandle(IntPtr hFile, IntPtr pguidVendor, uint metadataOptions, out IWICBitmapDecoder ppIDecoder);
            [PreserveSig] int CreateComponentInfo(ref Guid clsidComponent, out IntPtr ppIInfo);
            [PreserveSig] int CreateDecoder(ref Guid guidContainerFormat, IntPtr pguidVendor, out IWICBitmapDecoder ppIDecoder);
            [PreserveSig] int CreateEncoder(ref Guid guidContainerFormat, IntPtr pguidVendor, out IntPtr ppIEncoder);
            [PreserveSig] int CreatePalette(out IntPtr ppIPalette);
            [PreserveSig] int CreateFormatConverter(out IWICFormatConverter ppIFormatConverter);
        }

        [ComImport, Guid("9EDDE9E7-8DEE-47EA-99DF-E6FAF2ED44BF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IWICBitmapDecoder
        {
            [PreserveSig] int QueryCapability(IStream pIStream, out uint pdwCapability);
            [PreserveSig] int Initialize(IStream pIStream, uint cacheOptions);
            [PreserveSig] int GetContainerFormat(out Guid pguidContainerFormat);
            [PreserveSig] int GetDecoderInfo(out IntPtr ppIDecoderInfo);
            [PreserveSig] int CopyPalette(IntPtr pIPalette);
            [PreserveSig] int GetMetadataQueryReader(out IntPtr ppIMetadataQueryReader);
            [PreserveSig] int GetPreview(out IntPtr ppIBitmapSource);
            [PreserveSig] int GetColorContexts(uint cCount, IntPtr ppIColorContexts, out uint pcActualCount);
            [PreserveSig] int GetThumbnail(out IntPtr ppIThumbnail);
            [PreserveSig] int GetFrameCount(out uint pCount);
            [PreserveSig] int GetFrame(uint index, out IWICBitmapSource ppIBitmapFrame);
        }

        [ComImport, Guid("00000120-A8F2-4877-BA0A-FD2B6645FB94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IWICBitmapSource
        {
            [PreserveSig] int GetSize(out uint puiWidth, out uint puiHeight);
            [PreserveSig] int GetPixelFormat(out Guid pPixelFormat);
            [PreserveSig] int GetResolution(out double pDpiX, out double pDpiY);
            [PreserveSig] int CopyPalette(IntPtr pIPalette);
            [PreserveSig] int CopyPixels(IntPtr prc, uint cbStride, uint cbBufferSize, [Out, MarshalAs(UnmanagedType.LPArray)] byte[] pbBuffer);
        }

        [ComImport, Guid("00000301-A8F2-4877-BA0A-FD2B6645FB94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IWICFormatConverter
        {
            [PreserveSig] int GetSize(out uint puiWidth, out uint puiHeight);
            [PreserveSig] int GetPixelFormat(out Guid pPixelFormat);
            [PreserveSig] int GetResolution(out double pDpiX, out double pDpiY);
            [PreserveSig] int CopyPalette(IntPtr pIPalette);
            [PreserveSig] int CopyPixels(IntPtr prc, uint cbStride, uint cbBufferSize, [Out, MarshalAs(UnmanagedType.LPArray)] byte[] pbBuffer);
            [PreserveSig] int Initialize(IWICBitmapSource pISource, ref Guid dstFormat, int dither, IntPtr pIPalette, double alphaThresholdPercent, int paletteTranslate);
        }

        public static bool TryDecode(byte[] bytes, out byte[] rgbaBottomUp, out int width, out int height)
        {
            rgbaBottomUp = null;
            width = 0;
            height = 0;
            if (bytes == null || bytes.Length == 0) return false;
            object factoryObj = null;
            IStream stream = null;
            IWICBitmapDecoder decoder = null;
            IWICBitmapSource frame = null;
            IWICFormatConverter converter = null;
            IntPtr hGlobal = IntPtr.Zero;
            try
            {
                Guid clsid = ClsidWicImagingFactory, iid = IidWicImagingFactory;
                if (CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out factoryObj) != 0 || !(factoryObj is IWICImagingFactory factory))
                    return false;

                hGlobal = Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes, 0, hGlobal, bytes.Length);
                if (CreateStreamOnHGlobal(hGlobal, true, out stream) != 0 || stream == null)
                    return false;
                hGlobal = IntPtr.Zero; // owned by stream now

                if (factory.CreateDecoderFromStream(stream, IntPtr.Zero, 1, out decoder) != 0 || decoder == null)
                    return false;
                if (decoder.GetFrame(0, out frame) != 0 || frame == null)
                    return false;
                if (frame.GetSize(out uint w, out uint h) != 0)
                    return false;
                if (w == 0 || h == 0 || w > 8192 || h > 8192 || (long)w * h > 16777216)
                    return false;

                if (factory.CreateFormatConverter(out converter) != 0 || converter == null)
                    return false;
                Guid target = PixelFormat32bppRgba;
                if (converter.Initialize(frame, ref target, 0, IntPtr.Zero, 0.0, 0) != 0)
                    return false;

                uint stride = w * 4;
                var topDown = new byte[stride * h];
                if (converter.CopyPixels(IntPtr.Zero, stride, (uint)topDown.Length, topDown) != 0)
                    return false;

                // Flip rows top-down -> bottom-up for Unity Texture2D.LoadRawTextureData.
                var flipped = new byte[topDown.Length];
                int rowBytes = (int)stride;
                for (int y = 0; y < (int)h; y++)
                    Buffer.BlockCopy(topDown, ((int)h - 1 - y) * rowBytes, flipped, y * rowBytes, rowBytes);

                rgbaBottomUp = flipped;
                width = (int)w;
                height = (int)h;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (hGlobal != IntPtr.Zero) Marshal.FreeHGlobal(hGlobal);
                if (converter != null) Marshal.ReleaseComObject(converter);
                if (frame != null) Marshal.ReleaseComObject(frame);
                if (decoder != null) Marshal.ReleaseComObject(decoder);
                if (stream != null) Marshal.ReleaseComObject(stream);
                if (factoryObj != null) Marshal.ReleaseComObject(factoryObj);
            }
        }
    }
}
