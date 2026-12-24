using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Formats
{
    /// <summary>
    /// Stanford PLY reader supporting ASCII and Binary Little-Endian polygon meshes.
    /// </summary>
    public static class PlyReader
    {
        private class PlyProp
        {
            public string Name;
            public string Type;
            public bool IsList;
            public string CountType;
            public string ItemType;
        }

        public static Scene3D Read(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Arquivo PLY não encontrado.", filePath);

            byte[] data = File.ReadAllBytes(filePath);
            int headerEnd = FindHeaderEnd(data);
            if (headerEnd < 0)
                throw new InvalidDataException("Cabeçalho PLY inválido (end_header não encontrado).");

            string headerText = Encoding.ASCII.GetString(data, 0, headerEnd);
            string[] lines = headerText.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            bool isAscii = false;
            bool isBinaryLe = false;
            int vertexCount = 0;
            int faceCount = 0;
            List<PlyProp> vertexProps = new List<PlyProp>();
            List<PlyProp> faceProps = new List<PlyProp>();
            string currentElement = "";

            for (int i = 0; i < lines.Length; i++)
            {
                string[] p = lines[i].Trim().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;

                if (p[0] == "format" && p.Length >= 2)
                {
                    if (p[1] == "ascii") isAscii = true;
                    else if (p[1] == "binary_little_endian") isBinaryLe = true;
                    else throw new NotSupportedException("Formato PLY não suportado: " + p[1]);
                }
                else if (p[0] == "element" && p.Length >= 3)
                {
                    currentElement = p[1];
                    int cnt;
                    int.TryParse(p[2], out cnt);
                    if (currentElement == "vertex") vertexCount = cnt;
                    else if (currentElement == "face") faceCount = cnt;
                }
                else if (p[0] == "property")
                {
                    PlyProp prop = new PlyProp();
                    if (p.Length >= 5 && p[1] == "list")
                    {
                        prop.IsList = true;
                        prop.CountType = p[2];
                        prop.ItemType = p[3];
                        prop.Name = p[4];
                    }
                    else if (p.Length >= 3)
                    {
                        prop.IsList = false;
                        prop.Type = p[1];
                        prop.Name = p[2];
                    }

                    if (currentElement == "vertex") vertexProps.Add(prop);
                    else if (currentElement == "face") faceProps.Add(prop);
                }
            }

            Scene3D scene = new Scene3D();
            scene.SourcePath = filePath;
            MeshObject mesh = new MeshObject();
            mesh.Name = Path.GetFileNameWithoutExtension(filePath);

            if (isAscii)
                ParseAscii(data, headerEnd, vertexCount, faceCount, vertexProps, mesh);
            else if (isBinaryLe)
                ParseBinaryLe(data, headerEnd, vertexCount, faceCount, vertexProps, faceProps, mesh);
            else
                throw new InvalidDataException("Formato PLY não identificado no cabeçalho.");

            if (mesh.Triangles.Count > 0)
                scene.Objects.Add(mesh);

            return scene;
        }

        private static int FindHeaderEnd(byte[] data)
        {
            byte[] marker = Encoding.ASCII.GetBytes("end_header");
            for (int i = 0; i <= data.Length - marker.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < marker.Length; j++)
                {
                    if (data[i + j] != marker[j]) { match = false; break; }
                }
                if (match)
                {
                    int pos = i + marker.Length;
                    if (pos < data.Length && data[pos] == '\r') pos++;
                    if (pos < data.Length && data[pos] == '\n') pos++;
                    return pos;
                }
            }
            return -1;
        }

        private static void ParseAscii(byte[] data, int offset, int vCount, int fCount, List<PlyProp> vProps, MeshObject mesh)
        {
            int ix = FindPropIndex(vProps, "x");
            int iy = FindPropIndex(vProps, "y");
            int iz = FindPropIndex(vProps, "z");
            if (ix < 0) ix = 0;
            if (iy < 0) iy = 1;
            if (iz < 0) iz = 2;

            CultureInfo inv = CultureInfo.InvariantCulture;
            using (MemoryStream ms = new MemoryStream(data, offset, data.Length - offset))
            using (StreamReader sr = new StreamReader(ms, Encoding.ASCII))
            {
                for (int i = 0; i < vCount; i++)
                {
                    string line = sr.ReadLine();
                    if (line == null) break;
                    string[] p = line.Trim().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length <= Math.Max(ix, Math.Max(iy, iz))) continue;
                    double x, y, z;
                    double.TryParse(p[ix], NumberStyles.Float, inv, out x);
                    double.TryParse(p[iy], NumberStyles.Float, inv, out y);
                    double.TryParse(p[iz], NumberStyles.Float, inv, out z);
                    mesh.Vertices.Add(new Vec3(x, y, z));
                }

                for (int i = 0; i < fCount; i++)
                {
                    string line = sr.ReadLine();
                    if (line == null) break;
                    string[] p = line.Trim().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 4) continue;
                    int n;
                    if (!int.TryParse(p[0], out n) || n < 3 || p.Length < n + 1) continue;
                    int[] idx = new int[n];
                    for (int k = 0; k < n; k++) int.TryParse(p[k + 1], out idx[k]);
                    for (int k = 1; k + 1 < n; k++)
                        mesh.Triangles.Add(new Triangle(idx[0], idx[k], idx[k + 1], -1));
                }
            }
        }

        private static void ParseBinaryLe(byte[] data, int offset, int vCount, int fCount, List<PlyProp> vProps, List<PlyProp> fProps, MeshObject mesh)
        {
            using (MemoryStream ms = new MemoryStream(data, offset, data.Length - offset))
            using (BinaryReader br = new BinaryReader(ms))
            {
                for (int i = 0; i < vCount && ms.Position < ms.Length; i++)
                {
                    double x = 0, y = 0, z = 0;
                    for (int p = 0; p < vProps.Count; p++)
                    {
                        double val = ReadScalar(br, vProps[p].Type);
                        if (vProps[p].Name == "x") x = val;
                        else if (vProps[p].Name == "y") y = val;
                        else if (vProps[p].Name == "z") z = val;
                    }
                    mesh.Vertices.Add(new Vec3(x, y, z));
                }

                for (int i = 0; i < fCount && ms.Position < ms.Length; i++)
                {
                    for (int p = 0; p < fProps.Count; p++)
                    {
                        PlyProp fp = fProps[p];
                        if (fp.IsList)
                        {
                            int n = (int)ReadScalar(br, fp.CountType);
                            int[] idx = new int[n];
                            for (int k = 0; k < n; k++)
                                idx[k] = (int)ReadScalar(br, fp.ItemType);

                            if (fp.Name == "vertex_indices" || fp.Name == "vertex_index" || p == 0)
                            {
                                for (int k = 1; k + 1 < n; k++)
                                    mesh.Triangles.Add(new Triangle(idx[0], idx[k], idx[k + 1], -1));
                            }
                        }
                        else
                        {
                            ReadScalar(br, fp.Type);
                        }
                    }
                }
            }
        }

        private static double ReadScalar(BinaryReader br, string type)
        {
            switch (type)
            {
                case "char": case "int8": return br.ReadSByte();
                case "uchar": case "uint8": return br.ReadByte();
                case "short": case "int16": return br.ReadInt16();
                case "ushort": case "uint16": return br.ReadUInt16();
                case "int": case "int32": return br.ReadInt32();
                case "uint": case "uint32": return br.ReadUInt32();
                case "float": case "float32": return br.ReadSingle();
                case "double": case "float64": return br.ReadDouble();
                default: return br.ReadSingle();
            }
        }

        private static int FindPropIndex(List<PlyProp> props, string name)
        {
            for (int i = 0; i < props.Count; i++)
                if (props[i].Name == name) return i;
            return -1;
        }
    }
}
