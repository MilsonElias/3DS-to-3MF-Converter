using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Formats
{
    /// <summary>
    /// Wavefront OBJ + MTL reader and writer (supports multi-object, n-gon triangulation,
    /// negative indices, UVs, diffuse material colors, and texture maps).
    /// </summary>
    public static class ObjFormat
    {
        public static Scene3D Read(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Arquivo OBJ não encontrado.", filePath);

            Scene3D scene = new Scene3D();
            scene.SourcePath = filePath;

            CultureInfo inv = CultureInfo.InvariantCulture;
            List<Vec3> globalVerts = new List<Vec3>();
            List<Vec2> globalUvs = new List<Vec2>();
            Dictionary<string, int> matMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            MeshObject currentObj = new MeshObject();
            currentObj.Name = Path.GetFileNameWithoutExtension(filePath);
            Dictionary<long, int> currentVertRemap = new Dictionary<long, int>();
            int currentMatIdx = -1;

            string baseDir = Path.GetDirectoryName(filePath);

            using (StreamReader sr = new StreamReader(filePath, Encoding.UTF8, true))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    string t = line.Trim();
                    if (t.Length == 0 || t[0] == '#') continue;

                    if (t.StartsWith("v ", StringComparison.Ordinal) || t.StartsWith("v\t", StringComparison.Ordinal))
                    {
                        string[] p = SplitWs(t);
                        if (p.Length >= 4)
                        {
                            double x = ParseD(p[1], inv);
                            double y = ParseD(p[2], inv);
                            double z = ParseD(p[3], inv);
                            globalVerts.Add(new Vec3(x, y, z));
                        }
                    }
                    else if (t.StartsWith("vt ", StringComparison.Ordinal) || t.StartsWith("vt\t", StringComparison.Ordinal))
                    {
                        string[] p = SplitWs(t);
                        if (p.Length >= 3)
                        {
                            double u = ParseD(p[1], inv);
                            double v = ParseD(p[2], inv);
                            globalUvs.Add(new Vec2(u, v));
                        }
                    }
                    else if (t.StartsWith("o ", StringComparison.Ordinal) || t.StartsWith("g ", StringComparison.Ordinal))
                    {
                        string objName = t.Substring(2).Trim();
                        if (currentObj.Triangles.Count > 0)
                        {
                            scene.Objects.Add(currentObj);
                            currentObj = new MeshObject();
                            currentVertRemap.Clear();
                        }
                        if (!string.IsNullOrEmpty(objName))
                            currentObj.Name = objName;
                    }
                    else if (t.StartsWith("mtllib ", StringComparison.OrdinalIgnoreCase))
                    {
                        string mtlName = t.Substring(7).Trim();
                        if (!string.IsNullOrEmpty(baseDir))
                        {
                            string mtlPath = Path.Combine(baseDir, mtlName);
                            if (File.Exists(mtlPath))
                                LoadMtl(mtlPath, scene, matMap);
                        }
                    }
                    else if (t.StartsWith("usemtl ", StringComparison.OrdinalIgnoreCase))
                    {
                        string mName = t.Substring(7).Trim();
                        int idx;
                        if (!matMap.TryGetValue(mName, out idx))
                        {
                            MaterialInfo m = new MaterialInfo();
                            m.Name = mName;
                            idx = scene.Materials.Count;
                            scene.Materials.Add(m);
                            matMap[mName] = idx;
                        }
                        currentMatIdx = idx;
                    }
                    else if (t.StartsWith("f ", StringComparison.Ordinal) || t.StartsWith("f\t", StringComparison.Ordinal))
                    {
                        string[] p = SplitWs(t);
                        if (p.Length < 4) continue;

                        int[] faceLocalIndices = new int[p.Length - 1];
                        bool validFace = true;

                        for (int i = 1; i < p.Length; i++)
                        {
                            int vi, vti;
                            ParseFaceToken(p[i], globalVerts.Count, globalUvs.Count, out vi, out vti);
                            if (vi < 0 || vi >= globalVerts.Count)
                            {
                                validFace = false;
                                break;
                            }

                            long pairKey = ((long)vi << 32) | (uint)(vti + 1);
                            int localIdx;
                            if (!currentVertRemap.TryGetValue(pairKey, out localIdx))
                            {
                                localIdx = currentObj.Vertices.Count;
                                currentObj.Vertices.Add(globalVerts[vi]);
                                if (vti >= 0 && vti < globalUvs.Count)
                                    currentObj.UVs.Add(globalUvs[vti]);
                                else if (currentObj.UVs.Count > 0)
                                    currentObj.UVs.Add(new Vec2(0, 0));
                                currentVertRemap[pairKey] = localIdx;
                            }
                            faceLocalIndices[i - 1] = localIdx;
                        }

                        if (!validFace) continue;

                        // Fan triangulation for quads / n-gons
                        for (int i = 1; i + 1 < faceLocalIndices.Length; i++)
                        {
                            currentObj.Triangles.Add(new Triangle(
                                faceLocalIndices[0],
                                faceLocalIndices[i],
                                faceLocalIndices[i + 1],
                                currentMatIdx));
                        }
                    }
                }
            }

            if (currentObj.Triangles.Count > 0)
                scene.Objects.Add(currentObj);

            // Ensure UVs list matches Vertices count if partially populated
            for (int i = 0; i < scene.Objects.Count; i++)
            {
                MeshObject obj = scene.Objects[i];
                if (obj.UVs.Count > 0 && obj.UVs.Count < obj.Vertices.Count)
                {
                    while (obj.UVs.Count < obj.Vertices.Count)
                        obj.UVs.Add(new Vec2(0, 0));
                }
            }

            return scene;
        }

        private static void LoadMtl(string mtlPath, Scene3D scene, Dictionary<string, int> matMap)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            MaterialInfo cur = null;
            using (StreamReader sr = new StreamReader(mtlPath, Encoding.UTF8, true))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    string t = line.Trim();
                    if (t.Length == 0 || t[0] == '#') continue;

                    if (t.StartsWith("newmtl ", StringComparison.OrdinalIgnoreCase))
                    {
                        string name = t.Substring(7).Trim();
                        cur = new MaterialInfo();
                        cur.Name = name;
                        int idx = scene.Materials.Count;
                        scene.Materials.Add(cur);
                        matMap[name] = idx;
                    }
                    else if (cur != null && (t.StartsWith("Kd ", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Kd\t", StringComparison.OrdinalIgnoreCase)))
                    {
                        string[] p = SplitWs(t);
                        if (p.Length >= 4)
                        {
                            byte r = ClampByte(ParseD(p[1], inv) * 255.0);
                            byte g = ClampByte(ParseD(p[2], inv) * 255.0);
                            byte b = ClampByte(ParseD(p[3], inv) * 255.0);
                            cur.DiffuseColor = new ColorRgba(r, g, b, cur.DiffuseColor.A);
                        }
                    }
                    else if (cur != null && t.StartsWith("d ", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] p = SplitWs(t);
                        if (p.Length >= 2)
                        {
                            double op = Math.Max(0.0, Math.Min(1.0, ParseD(p[1], inv)));
                            cur.Opacity = (float)op;
                            cur.DiffuseColor = new ColorRgba(cur.DiffuseColor.R, cur.DiffuseColor.G, cur.DiffuseColor.B, ClampByte(op * 255.0));
                        }
                    }
                    else if (cur != null && t.StartsWith("map_Kd ", StringComparison.OrdinalIgnoreCase))
                    {
                        cur.TextureFileName = t.Substring(7).Trim();
                    }
                }
            }
        }

        public static void Write(Scene3D scene, string outputPath)
        {
            if (scene == null) throw new ArgumentNullException("scene");
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            CultureInfo inv = CultureInfo.InvariantCulture;
            using (StreamWriter sw = new StreamWriter(outputPath, false, new UTF8Encoding(false)))
            {
                sw.WriteLine("# Generated by 3DForge - 3D Printing Converter");
                int vOffset = 1;
                int vtOffset = 1;

                for (int o = 0; o < scene.Objects.Count; o++)
                {
                    MeshObject obj = scene.Objects[o];
                    sw.WriteLine("o " + (string.IsNullOrEmpty(obj.Name) ? ("Object_" + (o + 1)) : obj.Name));

                    for (int v = 0; v < obj.Vertices.Count; v++)
                    {
                        Vec3 p = obj.Vertices[v];
                        sw.WriteLine(string.Format(inv, "v {0:0.######} {1:0.######} {2:0.######}", p.X, p.Y, p.Z));
                    }

                    bool hasUv = obj.UVs != null && obj.UVs.Count == obj.Vertices.Count;
                    if (hasUv)
                    {
                        for (int u = 0; u < obj.UVs.Count; u++)
                        {
                            Vec2 uv = obj.UVs[u];
                            sw.WriteLine(string.Format(inv, "vt {0:0.######} {1:0.######}", uv.U, uv.V));
                        }
                    }

                    for (int t = 0; t < obj.Triangles.Count; t++)
                    {
                        Triangle tri = obj.Triangles[t];
                        int a = tri.V0 + vOffset;
                        int b = tri.V1 + vOffset;
                        int c = tri.V2 + vOffset;
                        if (hasUv)
                        {
                            int ua = tri.V0 + vtOffset;
                            int ub = tri.V1 + vtOffset;
                            int uc = tri.V2 + vtOffset;
                            sw.WriteLine(string.Format(inv, "f {0}/{3} {1}/{4} {2}/{5}", a, b, c, ua, ub, uc));
                        }
                        else
                        {
                            sw.WriteLine(string.Format(inv, "f {0} {1} {2}", a, b, c));
                        }
                    }

                    vOffset += obj.Vertices.Count;
                    if (hasUv) vtOffset += obj.UVs.Count;
                }
            }
        }

        private static void ParseFaceToken(string tok, int totalV, int totalVt, out int vi, out int vti)
        {
            vi = -1;
            vti = -1;
            string[] parts = tok.Split('/');
            int rawV;
            if (parts.Length >= 1 && int.TryParse(parts[0], out rawV))
                vi = (rawV < 0) ? (totalV + rawV) : (rawV - 1);

            int rawVt;
            if (parts.Length >= 2 && !string.IsNullOrEmpty(parts[1]) && int.TryParse(parts[1], out rawVt))
                vti = (rawVt < 0) ? (totalVt + rawVt) : (rawVt - 1);
        }

        private static string[] SplitWs(string s)
        {
            return s.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static double ParseD(string s, CultureInfo inv)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, inv, out v) ? v : 0.0;
        }

        private static byte ClampByte(double v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return (byte)Math.Round(v);
        }
    }
}
