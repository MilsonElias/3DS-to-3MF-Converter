using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace ThreeDsToThreeMf.Formats
{
    /// <summary>
    /// Loads 3DS texture images (PNG, JPG, BMP, GIF, TIFF, and pure-C# TGA)
    /// and converts them into 3MF-compliant PNG or JPEG byte arrays.
    /// </summary>
    public static class TextureLoader
    {
        public static bool TryLoadTextureFor3Mf(
            string sourceModelPath,
            string textureReference,
            out byte[] outputBytes,
            out string contentType,
            out string extension)
        {
            outputBytes = null;
            contentType = "image/png";
            extension = ".png";

            if (string.IsNullOrEmpty(textureReference))
                return false;

            string resolvedPath = ResolveTexturePath(sourceModelPath, textureReference);
            if (resolvedPath == null)
                return false;

            string ext = Path.GetExtension(resolvedPath).ToLowerInvariant();
            try
            {
                if (ext == ".png")
                {
                    outputBytes = File.ReadAllBytes(resolvedPath);
                    contentType = "image/png";
                    extension = ".png";
                    return true;
                }
                if (ext == ".jpg" || ext == ".jpeg")
                {
                    outputBytes = File.ReadAllBytes(resolvedPath);
                    contentType = "image/jpeg";
                    extension = ".jpg";
                    return true;
                }
                if (ext == ".tga")
                {
                    using (Bitmap bmp = DecodeTga(resolvedPath))
                    {
                        if (bmp == null) return false;
                        outputBytes = EncodeBitmapAsPng(bmp);
                        contentType = "image/png";
                        extension = ".png";
                        return true;
                    }
                }
                // BMP, GIF, TIF, etc. -> PNG
                using (Image img = Image.FromFile(resolvedPath))
                using (MemoryStream ms = new MemoryStream())
                {
                    img.Save(ms, ImageFormat.Png);
                    outputBytes = ms.ToArray();
                    contentType = "image/png";
                    extension = ".png";
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string ResolveTexturePath(string sourceModelPath, string texRef)
        {
            string cleanRef = texRef.Trim().Replace('/', '\\');
            if (File.Exists(cleanRef)) return cleanRef;

            string baseDir = string.IsNullOrEmpty(sourceModelPath) ? null : Path.GetDirectoryName(sourceModelPath);
            if (string.IsNullOrEmpty(baseDir) || !Directory.Exists(baseDir))
                return null;

            string fileName = Path.GetFileName(cleanRef);
            string[] candidateDirs = new string[]
            {
                baseDir,
                Path.Combine(baseDir, "textures"),
                Path.Combine(baseDir, "Textures"),
                Path.Combine(baseDir, "maps"),
                Path.Combine(baseDir, "Maps")
            };

            // Direct match
            for (int i = 0; i < candidateDirs.Length; i++)
            {
                string d = candidateDirs[i];
                if (!Directory.Exists(d)) continue;
                string direct = Path.Combine(d, fileName);
                if (File.Exists(direct)) return direct;
            }

            // Case-insensitive & 8.3 DOS name fallback (common in legacy 3DS files)
            string baseNoExt = Path.GetFileNameWithoutExtension(fileName);
            for (int i = 0; i < candidateDirs.Length; i++)
            {
                string d = candidateDirs[i];
                if (!Directory.Exists(d)) continue;
                string[] files = Directory.GetFiles(d);
                for (int f = 0; f < files.Length; f++)
                {
                    string fName = Path.GetFileName(files[f]);
                    if (string.Equals(fName, fileName, StringComparison.OrdinalIgnoreCase))
                        return files[f];
                }
                // Match by stem if extension changed (e.g. .tga -> .png)
                for (int f = 0; f < files.Length; f++)
                {
                    string fStem = Path.GetFileNameWithoutExtension(files[f]);
                    string fExt = Path.GetExtension(files[f]).ToLowerInvariant();
                    if (string.Equals(fStem, baseNoExt, StringComparison.OrdinalIgnoreCase) &&
                        (fExt == ".png" || fExt == ".jpg" || fExt == ".jpeg" || fExt == ".tga" || fExt == ".bmp"))
                    {
                        return files[f];
                    }
                }
            }

            return null;
        }

        private static byte[] EncodeBitmapAsPng(Bitmap bmp)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Pure C# TGA decoder supporting uncompressed & RLE-compressed 8/24/32-bit images.
        /// </summary>
        public static Bitmap DecodeTga(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            return DecodeTgaBytes(data);
        }

        public static Bitmap DecodeTgaBytes(byte[] data)
        {
            if (data == null || data.Length < 18) return null;

            byte idLength = data[0];
            byte colorMapType = data[1];
            byte imageType = data[2];
            int colorMapLength = BitConverter.ToUInt16(data, 5);
            byte colorMapEntrySize = data[7];
            int width = BitConverter.ToUInt16(data, 12);
            int height = BitConverter.ToUInt16(data, 14);
            byte bpp = data[16];
            byte descriptor = data[17];

            if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
                return null;

            bool isRle = (imageType == 10 || imageType == 11);
            bool isGray = (imageType == 3 || imageType == 11);
            bool isTrueColor = (imageType == 2 || imageType == 10);
            if (!isGray && !isTrueColor) return null;

            int bytesPerPixel = bpp / 8;
            if (bytesPerPixel != 1 && bytesPerPixel != 3 && bytesPerPixel != 4)
                return null;

            int offset = 18 + idLength;
            if (colorMapType == 1)
                offset += colorMapLength * ((colorMapEntrySize + 7) / 8);

            if (offset >= data.Length) return null;

            int pixelCount = width * height;
            byte[] bgra = new byte[pixelCount * 4];
            int p = 0;

            if (!isRle)
            {
                for (int i = 0; i < pixelCount && offset + bytesPerPixel <= data.Length; i++)
                {
                    ReadTgaPixel(data, ref offset, bytesPerPixel, isGray, bgra, p * 4);
                    p++;
                }
            }
            else
            {
                while (p < pixelCount && offset < data.Length)
                {
                    byte header = data[offset++];
                    int count = (header & 0x7F) + 1;
                    if ((header & 0x80) != 0)
                    {
                        if (offset + bytesPerPixel > data.Length) break;
                        byte[] px = new byte[4];
                        ReadTgaPixel(data, ref offset, bytesPerPixel, isGray, px, 0);
                        for (int k = 0; k < count && p < pixelCount; k++)
                        {
                            Buffer.BlockCopy(px, 0, bgra, p * 4, 4);
                            p++;
                        }
                    }
                    else
                    {
                        for (int k = 0; k < count && p < pixelCount && offset + bytesPerPixel <= data.Length; k++)
                        {
                            ReadTgaPixel(data, ref offset, bytesPerPixel, isGray, bgra, p * 4);
                            p++;
                        }
                    }
                }
            }

            bool topOrigin = (descriptor & 0x20) != 0;
            Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                {
                    int srcRow = topOrigin ? y : (height - 1 - y);
                    IntPtr destRowPtr = new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride);
                    Marshal.Copy(bgra, srcRow * stride, destRowPtr, stride);
                }
            }
            finally
            {
                bmp.UnlockBits(bd);
            }
            return bmp;
        }

        private static void ReadTgaPixel(byte[] data, ref int offset, int bpp, bool isGray, byte[] dst, int dstOffset)
        {
            if (isGray && bpp == 1)
            {
                byte g = data[offset++];
                dst[dstOffset] = g;
                dst[dstOffset + 1] = g;
                dst[dstOffset + 2] = g;
                dst[dstOffset + 3] = 255;
            }
            else if (bpp == 3)
            {
                dst[dstOffset] = data[offset++];
                dst[dstOffset + 1] = data[offset++];
                dst[dstOffset + 2] = data[offset++];
                dst[dstOffset + 3] = 255;
            }
            else if (bpp == 4)
            {
                dst[dstOffset] = data[offset++];
                dst[dstOffset + 1] = data[offset++];
                dst[dstOffset + 2] = data[offset++];
                dst[dstOffset + 3] = data[offset++];
            }
        }
    }
}
