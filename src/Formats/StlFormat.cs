using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Formats
{
    /// <summary>
    /// Fast reader & writer for Binary and ASCII STL files (universal 3D printing format).
    /// </summary>
    public static class StlFormat
    {
        public static Scene3D Read(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Arquivo STL não encontrado.", filePath);

            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length < 15)
                throw new InvalidDataException("Arquivo STL muito pequeno ou corrompido.");

            Scene3D scene = new Scene3D();
            scene.SourcePath = filePath;
            MeshObject mesh = new MeshObject();
            mesh.Name = Path.GetFileNameWithoutExtension(filePath);

            if (IsBinaryStl(bytes))
                ParseBinary(bytes, mesh);
            else
                ParseAscii(bytes, mesh);

            if (mesh.Triangles.Count > 0)
                scene.Objects.Add(mesh);
            else
                scene.Warnings.Add("Nenhum triângulo encontrado no arquivo STL.");

            return scene;
        }

        private static bool IsBinaryStl(byte[] bytes)
        {
            if (bytes.Length >= 84)
            {
                uint triCount = BitConverter.ToUInt32(bytes, 80);
                long expectedSize = 84L + (long)triCount * 50L;
                if (expectedSize == bytes.Length)
                    return true;
            }

            // Check if header starts with "solid" and contains "facet"
            int checkLen = Math.Min(bytes.Length, 512);
            string head = Encoding.ASCII.GetString(bytes, 0, checkLen);
            if (head.TrimStart().StartsWith("solid", StringComparison.OrdinalIgnoreCase) &&
                head.IndexOf("facet", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            return bytes.Length >= 84;
        }

        private static void ParseBinary(byte[] bytes, MeshObject mesh)
        {
            uint triCount = BitConverter.ToUInt32(bytes, 80);
            int maxPossible = (bytes.Length - 84) / 50;
            int count = (int)Math.Min((long)triCount, (long)maxPossible);

            mesh.Vertices.Capacity = count * 3;
            mesh.Triangles.Capacity = count;

            int pos = 84;
            for (int i = 0; i < count; i++)
            {
                pos += 12; // skip stored face normal
                float x0 = BitConverter.ToSingle(bytes, pos); pos += 4;
                float y0 = BitConverter.ToSingle(bytes, pos); pos += 4;
                float z0 = BitConverter.ToSingle(bytes, pos); pos += 4;

                float x1 = BitConverter.ToSingle(bytes, pos); pos += 4;
                float y1 = BitConverter.ToSingle(bytes, pos); pos += 4;
                float z1 = BitConverter.ToSingle(bytes, pos); pos += 4;

                float x2 = BitConverter.ToSingle(bytes, pos); pos += 4;
                float y2 = BitConverter.ToSingle(bytes, pos); pos += 4;
                float z2 = BitConverter.ToSingle(bytes, pos); pos += 4;

                pos += 2; // attribute byte count

                int baseIdx = mesh.Vertices.Count;
                mesh.Vertices.Add(new Vec3(x0, y0, z0));
                mesh.Vertices.Add(new Vec3(x1, y1, z1));
                mesh.Vertices.Add(new Vec3(x2, y2, z2));
                mesh.Triangles.Add(new Triangle(baseIdx, baseIdx + 1, baseIdx + 2, -1));
            }
        }

        private static void ParseAscii(byte[] bytes, MeshObject mesh)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            List<Vec3> loopVerts = new List<Vec3>(4);

            using (MemoryStream ms = new MemoryStream(bytes))
            using (StreamReader sr = new StreamReader(ms, Encoding.ASCII))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    string t = line.Trim();
                    if (t.StartsWith("vertex ", StringComparison.OrdinalIgnoreCase) ||
                        t.StartsWith("vertex\t", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] parts = t.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 4)
                        {
                            double x, y, z;
                            if (double.TryParse(parts[1], NumberStyles.Float, inv, out x) &&
                                double.TryParse(parts[2], NumberStyles.Float, inv, out y) &&
                                double.TryParse(parts[3], NumberStyles.Float, inv, out z))
                            {
                                loopVerts.Add(new Vec3(x, y, z));
                            }
                        }
                    }
                    else if (t.StartsWith("endloop", StringComparison.OrdinalIgnoreCase))
                    {
                        if (loopVerts.Count >= 3)
                        {
                            int baseIdx = mesh.Vertices.Count;
                            for (int i = 0; i < loopVerts.Count; i++)
                                mesh.Vertices.Add(loopVerts[i]);
                            for (int i = 1; i + 1 < loopVerts.Count; i++)
                                mesh.Triangles.Add(new Triangle(baseIdx, baseIdx + i, baseIdx + i + 1, -1));
                        }
                        loopVerts.Clear();
                    }
                }
            }
        }

        public static void WriteBinary(Scene3D scene, string outputPath)
        {
            if (scene == null) throw new ArgumentNullException("scene");
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            uint totalTris = 0;
            for (int i = 0; i < scene.Objects.Count; i++)
                totalTris += (uint)scene.Objects[i].Triangles.Count;

            using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                byte[] header = new byte[80];
                byte[] tag = Encoding.ASCII.GetBytes("3DForge Binary STL - Ready for 3D Printing");
                Buffer.BlockCopy(tag, 0, header, 0, Math.Min(tag.Length, 80));
                bw.Write(header);
                bw.Write(totalTris);

                for (int o = 0; o < scene.Objects.Count; o++)
                {
                    MeshObject obj = scene.Objects[o];
                    for (int t = 0; t < obj.Triangles.Count; t++)
                    {
                        Triangle tri = obj.Triangles[t];
                        Vec3 a = obj.Vertices[tri.V0];
                        Vec3 b = obj.Vertices[tri.V1];
                        Vec3 c = obj.Vertices[tri.V2];
                        Vec3 n = Vec3.Cross(b - a, c - a).Normalized();

                        bw.Write((float)n.X); bw.Write((float)n.Y); bw.Write((float)n.Z);
                        bw.Write((float)a.X); bw.Write((float)a.Y); bw.Write((float)a.Z);
                        bw.Write((float)b.X); bw.Write((float)b.Y); bw.Write((float)b.Z);
                        bw.Write((float)c.X); bw.Write((float)c.Y); bw.Write((float)c.Z);
                        bw.Write((ushort)0);
                    }
                }
            }
        }
    }
}
