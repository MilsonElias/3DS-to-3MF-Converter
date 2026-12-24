using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Processing
{
    /// <summary>
    /// Fast, thread-safe pure-C# 3D software Z-buffer renderer that produces
    /// crisp 2x2 anti-aliased isometric PNG thumbnails (256x256) for Windows Explorer
    /// 3MF previews, slicers (Bambu/Prusa/Orca/Cura), and the in-app queue.
    /// </summary>
    public static class ThumbnailRenderer
    {
        public static byte[] RenderPng(Scene3D scene, int outputSize)
        {
            if (scene == null || scene.Objects == null || scene.Objects.Count == 0)
                return null;

            if (outputSize < 64) outputSize = 64;
            if (outputSize > 512) outputSize = 512;

            // Render at 2x resolution for crisp anti-aliasing via 2x2 box downsample
            int ss = 2;
            int w = outputSize * ss;
            int h = outputSize * ss;

            Vec3 bMin, bMax;
            MeshProcessor.ComputeBounds(scene, out bMin, out bMax);
            Vec3 center = new Vec3(
                (bMin.X + bMax.X) * 0.5,
                (bMin.Y + bMax.Y) * 0.5,
                (bMin.Z + bMax.Z) * 0.5);
            Vec3 size = bMax - bMin;
            double maxExtent = Math.Max(size.X, Math.Max(size.Y, size.Z));
            if (maxExtent < 1e-6) return null;

            // Classic isometric 3/4 studio camera (Z-up)
            double yaw = 0.75;   // ~43 deg
            double pitch = 0.48; // ~27.5 deg
            double cosY = Math.Cos(yaw), sinY = Math.Sin(yaw);
            double cosP = Math.Cos(pitch), sinP = Math.Sin(pitch);

            // Camera basis vectors in world space
            Vec3 viewDir = new Vec3(cosP * cosY, cosP * sinY, sinP).Normalized(); // from center toward camera
            Vec3 worldUp = new Vec3(0, 0, 1);
            Vec3 right = Vec3.Cross(worldUp, viewDir).Normalized();
            Vec3 up = Vec3.Cross(viewDir, right).Normalized();

            // Project bounding box 8 corners to find exact tight orthographic framing
            double minU = double.MaxValue, maxU = double.MinValue;
            double minV = double.MaxValue, maxV = double.MinValue;
            for (int ix = 0; ix < 2; ix++)
            for (int iy = 0; iy < 2; iy++)
            for (int iz = 0; iz < 2; iz++)
            {
                Vec3 c = new Vec3(
                    ix == 0 ? bMin.X : bMax.X,
                    iy == 0 ? bMin.Y : bMax.Y,
                    iz == 0 ? bMin.Z : bMax.Z) - center;
                double pu = Vec3.Dot(c, right);
                double pv = Vec3.Dot(c, up);
                if (pu < minU) minU = pu;
                if (pu > maxU) maxU = pu;
                if (pv < minV) minV = pv;
                if (pv > maxV) maxV = pv;
            }

            double spanU = Math.Max(1e-6, maxU - minU);
            double spanV = Math.Max(1e-6, maxV - minV);
            double midU = (minU + maxU) * 0.5;
            double midV = (minV + maxV) * 0.5;

            double margin = 0.84; // leave clean 8% padding around edges
            double scale = Math.Min((w * margin) / spanU, (h * margin) / spanV);

            // Allocate RGBA framebuffer + float depth buffer
            byte[] fb = new byte[w * h * 4]; // transparent (0,0,0,0) background
            float[] zbuf = new float[w * h];
            for (int i = 0; i < zbuf.Length; i++)
                zbuf[i] = float.NegativeInfinity;

            // Studio 3-point lighting directions (in world space, pointing toward light)
            Vec3 keyLight = (viewDir * 0.65 + right * 0.45 + up * 0.60).Normalized();
            Vec3 fillLight = (viewDir * 0.40 - right * 0.75 + up * 0.25).Normalized();
            Vec3 rimLight = (viewDir * -0.40 + up * 0.85 - right * 0.20).Normalized();
            Vec3 halfVec = (keyLight + viewDir).Normalized();

            // Default 3D-printer filament color (vibrant modern sky-blue)
            ColorRgba defaultColor = new ColorRgba(62, 166, 232, 255);

            // Count total triangles so huge meshes (>300k tris) remain blazingly fast
            int totalTris = 0;
            for (int o = 0; o < scene.Objects.Count; o++)
                totalTris += scene.Objects[o].Triangles.Count;
            int step = (totalTris > 350000) ? (totalTris / 250000) : 1;
            if (step < 1) step = 1;

            // Soft ground shadow ellipse underneath model
            DrawGroundShadow(fb, w, h, bMin, bMax, center, right, up, midU, midV, scale);

            for (int o = 0; o < scene.Objects.Count; o++)
            {
                MeshObject obj = scene.Objects[o];
                int vCount = obj.Vertices.Count;
                if (vCount == 0 || obj.Triangles.Count == 0) continue;

                // Pre-project all vertices of this object
                float[] sx = new float[vCount];
                float[] sy = new float[vCount];
                float[] sz = new float[vCount];

                for (int v = 0; v < vCount; v++)
                {
                    Vec3 rel = obj.Vertices[v] - center;
                    double pu = Vec3.Dot(rel, right);
                    double pv = Vec3.Dot(rel, up);
                    double pz = Vec3.Dot(rel, viewDir);
                    sx[v] = (float)((pu - midU) * scale + w * 0.5);
                    sy[v] = (float)(h * 0.5 - (pv - midV) * scale);
                    sz[v] = (float)pz;
                }

                for (int t = 0; t < obj.Triangles.Count; t += step)
                {
                    Triangle tri = obj.Triangles[t];
                    if (tri.V0 < 0 || tri.V0 >= vCount ||
                        tri.V1 < 0 || tri.V1 >= vCount ||
                        tri.V2 < 0 || tri.V2 >= vCount)
                        continue;

                    float x0 = sx[tri.V0], y0 = sy[tri.V0], z0 = sz[tri.V0];
                    float x1 = sx[tri.V1], y1 = sy[tri.V1], z1 = sz[tri.V1];
                    float x2 = sx[tri.V2], y2 = sy[tri.V2], z2 = sz[tri.V2];

                    float area2 = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0);
                    if (Math.Abs(area2) < 0.05f) continue;

                    // Compute face normal for lighting
                    Vec3 a = obj.Vertices[tri.V0];
                    Vec3 b = obj.Vertices[tri.V1];
                    Vec3 c = obj.Vertices[tri.V2];
                    Vec3 n = Vec3.Cross(b - a, c - a).Normalized();

                    // Two-sided illumination so even open shells render cleanly
                    if (Vec3.Dot(n, viewDir) < 0)
                        n = n * -1.0;

                    double ndlKey = Math.Max(0.0, Vec3.Dot(n, keyLight));
                    double ndlFill = Math.Max(0.0, Vec3.Dot(n, fillLight));
                    double ndlRim = Math.Max(0.0, Vec3.Dot(n, rimLight));
                    double spec = Math.Pow(Math.Max(0.0, Vec3.Dot(n, halfVec)), 28.0) * 0.28;

                    double light = 0.24 + ndlKey * 0.68 + ndlFill * 0.22 + ndlRim * 0.14;

                    ColorRgba baseCol = defaultColor;
                    if (tri.MaterialIndex >= 0 && scene.Materials != null && tri.MaterialIndex < scene.Materials.Count)
                    {
                        ColorRgba mc = scene.Materials[tri.MaterialIndex].DiffuseColor;
                        // Avoid pitch-black materials turning invisible in dark Explorer
                        byte mr = mc.R < 28 ? (byte)28 : mc.R;
                        byte mg = mc.G < 28 ? (byte)28 : mc.G;
                        byte mb = mc.B < 28 ? (byte)28 : mc.B;
                        baseCol = new ColorRgba(mr, mg, mb, 255);
                    }

                    byte cr = ClampByte(baseCol.R * light + spec * 255.0);
                    byte cg = ClampByte(baseCol.G * light + spec * 255.0);
                    byte cb = ClampByte(baseCol.B * light + spec * 255.0);

                    RasterizeTriangle(fb, zbuf, w, h, x0, y0, z0, x1, y1, z1, x2, y2, z2, area2, cr, cg, cb);
                }
            }

            // 2x2 box-filter downsample from (w x h) -> (outputSize x outputSize)
            byte[] outBgra = new byte[outputSize * outputSize * 4];
            for (int y = 0; y < outputSize; y++)
            {
                int sy0 = (y * 2) * w;
                int sy1 = (y * 2 + 1) * w;
                for (int x = 0; x < outputSize; x++)
                {
                    int i00 = (sy0 + x * 2) * 4;
                    int i10 = (sy0 + x * 2 + 1) * 4;
                    int i01 = (sy1 + x * 2) * 4;
                    int i11 = (sy1 + x * 2 + 1) * 4;

                    int a00 = fb[i00 + 3], a10 = fb[i10 + 3], a01 = fb[i01 + 3], a11 = fb[i11 + 3];
                    int sumA = a00 + a10 + a01 + a11;
                    int dst = (y * outputSize + x) * 4;
                    if (sumA == 0) continue;

                    // Alpha-weighted average to prevent dark fringes on transparent edges
                    int bSum = fb[i00] * a00 + fb[i10] * a10 + fb[i01] * a01 + fb[i11] * a11;
                    int gSum = fb[i00 + 1] * a00 + fb[i10 + 1] * a10 + fb[i01 + 1] * a01 + fb[i11 + 1] * a11;
                    int rSum = fb[i00 + 2] * a00 + fb[i10 + 2] * a10 + fb[i01 + 2] * a01 + fb[i11 + 2] * a11;

                    outBgra[dst] = (byte)(bSum / sumA);
                    outBgra[dst + 1] = (byte)(gSum / sumA);
                    outBgra[dst + 2] = (byte)(rSum / sumA);
                    outBgra[dst + 3] = (byte)(sumA / 4);
                }
            }

            using (Bitmap bmp = new Bitmap(outputSize, outputSize, PixelFormat.Format32bppArgb))
            {
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, outputSize, outputSize), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int rowBytes = outputSize * 4;
                    for (int y = 0; y < outputSize; y++)
                    {
                        IntPtr rowPtr = new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride);
                        Marshal.Copy(outBgra, y * rowBytes, rowPtr, rowBytes);
                    }
                }
                finally
                {
                    bmp.UnlockBits(bd);
                }

                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    return ms.ToArray();
                }
            }
        }

        private static void DrawGroundShadow(
            byte[] fb, int w, int h,
            Vec3 bMin, Vec3 bMax, Vec3 center,
            Vec3 right, Vec3 up,
            double midU, double midV, double scale)
        {
            // Project center of the base (Z = bMin.Z)
            Vec3 baseCenter = new Vec3(center.X, center.Y, bMin.Z) - center;
            double cu = Vec3.Dot(baseCenter, right);
            double cv = Vec3.Dot(baseCenter, up);
            float cx = (float)((cu - midU) * scale + w * 0.5);
            float cy = (float)(h * 0.5 - (cv - midV) * scale);

            double rxWorld = Math.Max(bMax.X - bMin.X, bMax.Y - bMin.Y) * 0.62;
            float rx = (float)(rxWorld * scale);
            float ry = rx * 0.42f;
            if (rx < 4 || ry < 2) return;

            int minX = Math.Max(0, (int)Math.Floor(cx - rx));
            int maxX = Math.Min(w - 1, (int)Math.Ceiling(cx + rx));
            int minY = Math.Max(0, (int)Math.Floor(cy - ry));
            int maxY = Math.Min(h - 1, (int)Math.Ceiling(cy + ry));

            for (int y = minY; y <= maxY; y++)
            {
                float dy = (y - cy) / ry;
                float dy2 = dy * dy;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x - cx) / rx;
                    float d2 = dx * dx + dy2;
                    if (d2 >= 1.0f) continue;

                    float falloff = 1.0f - d2;
                    byte alpha = (byte)(falloff * falloff * 58.0f);
                    int idx = (y * w + x) * 4;
                    fb[idx] = 15;
                    fb[idx + 1] = 20;
                    fb[idx + 2] = 30;
                    fb[idx + 3] = alpha;
                }
            }
        }

        private static void RasterizeTriangle(
            byte[] fb, float[] zbuf, int w, int h,
            float x0, float y0, float z0,
            float x1, float y1, float z1,
            float x2, float y2, float z2,
            float area2,
            byte r, byte g, byte b)
        {
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2))));
            int maxX = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2))));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2))));
            int maxY = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2))));

            if (minX > maxX || minY > maxY) return;

            float invArea = 1.0f / area2;
            bool flipSign = area2 < 0;

            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                int rowOffset = y * w;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f;

                    float e0 = (x1 - x0) * (py - y0) - (y1 - y0) * (px - x0);
                    float e1 = (x2 - x1) * (py - y1) - (y2 - y1) * (px - x1);
                    float e2 = (x0 - x2) * (py - y2) - (y0 - y2) * (px - x2);

                    if (flipSign)
                    {
                        if (e0 > 0 || e1 > 0 || e2 > 0) continue;
                    }
                    else
                    {
                        if (e0 < 0 || e1 < 0 || e2 < 0) continue;
                    }

                    float w0 = e1 * invArea;
                    float w1 = e2 * invArea;
                    float w2 = e0 * invArea;
                    float z = w0 * z0 + w1 * z1 + w2 * z2;

                    int pIdx = rowOffset + x;
                    if (z > zbuf[pIdx])
                    {
                        zbuf[pIdx] = z;
                        int cIdx = pIdx * 4;
                        fb[cIdx] = b;
                        fb[cIdx + 1] = g;
                        fb[cIdx + 2] = r;
                        fb[cIdx + 3] = 255;
                    }
                }
            }
        }

        private static byte ClampByte(double v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return (byte)Math.Round(v);
        }
    }
}
