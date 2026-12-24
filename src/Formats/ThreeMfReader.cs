using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Xml;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Formats
{
    /// <summary>
    /// Reads 3MF archives (supports Swap mode 3MF -> 3DS and inspecting generated 3MF files).
    /// </summary>
    public static class ThreeMfReader
    {
        public static Scene3D Read(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Arquivo 3MF não encontrado.", filePath);

            Scene3D scene = new Scene3D();
            scene.SourcePath = filePath;

            using (ZipArchive zip = ZipFile.OpenRead(filePath))
            {
                ZipArchiveEntry modelEntry = FindModelEntry(zip);
                if (modelEntry == null)
                    throw new InvalidDataException("Arquivo 3MF inválido: nenhum arquivo .model encontrado.");

                using (Stream s = modelEntry.Open())
                {
                    ParseModelXml(s, scene);
                }
            }

            return scene;
        }

        private static ZipArchiveEntry FindModelEntry(ZipArchive zip)
        {
            // Standard location
            for (int i = 0; i < zip.Entries.Count; i++)
            {
                string full = zip.Entries[i].FullName.Replace('\\', '/');
                if (string.Equals(full, "3D/3dmodel.model", StringComparison.OrdinalIgnoreCase))
                    return zip.Entries[i];
            }
            // Fallback: any .model file
            for (int i = 0; i < zip.Entries.Count; i++)
            {
                if (zip.Entries[i].FullName.EndsWith(".model", StringComparison.OrdinalIgnoreCase))
                    return zip.Entries[i];
            }
            return null;
        }

        private static void ParseModelXml(Stream stream, Scene3D scene)
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(stream);

            CultureInfo inv = CultureInfo.InvariantCulture;
            Dictionary<string, List<int>> baseMatGroups = new Dictionary<string, List<int>>();
            Dictionary<string, MeshObject> objectsById = new Dictionary<string, MeshObject>();

            XmlNodeList baseMatNodes = doc.GetElementsByTagName("basematerials");
            foreach (XmlNode bmNode in baseMatNodes)
            {
                string groupId = GetAttr(bmNode, "id");
                List<int> indices = new List<int>();
                foreach (XmlNode child in bmNode.ChildNodes)
                {
                    if (child.LocalName == "base")
                    {
                        MaterialInfo m = new MaterialInfo();
                        m.Name = GetAttr(child, "name");
                        if (string.IsNullOrEmpty(m.Name)) m.Name = "Material_" + scene.Materials.Count;
                        m.DiffuseColor = ParseHexColor(GetAttr(child, "displaycolor"));
                        int idx = scene.Materials.Count;
                        scene.Materials.Add(m);
                        indices.Add(idx);
                    }
                }
                if (!string.IsNullOrEmpty(groupId))
                    baseMatGroups[groupId] = indices;
            }

            XmlNodeList objNodes = doc.GetElementsByTagName("object");
            foreach (XmlNode objNode in objNodes)
            {
                string id = GetAttr(objNode, "id");
                string name = GetAttr(objNode, "name");
                if (string.IsNullOrEmpty(name)) name = "Object_" + id;
                string objPid = GetAttr(objNode, "pid");
                string objPIndex = GetAttr(objNode, "pindex");

                XmlNode meshNode = FindChild(objNode, "mesh");
                if (meshNode == null) continue;

                MeshObject mesh = new MeshObject();
                mesh.Name = name;

                XmlNode vertsNode = FindChild(meshNode, "vertices");
                if (vertsNode != null)
                {
                    foreach (XmlNode vNode in vertsNode.ChildNodes)
                    {
                        if (vNode.LocalName != "vertex") continue;
                        double x = ParseDouble(GetAttr(vNode, "x"), inv);
                        double y = ParseDouble(GetAttr(vNode, "y"), inv);
                        double z = ParseDouble(GetAttr(vNode, "z"), inv);
                        mesh.Vertices.Add(new Vec3(x, y, z));
                    }
                }

                int defaultMat = ResolveMaterial(baseMatGroups, objPid, objPIndex);

                XmlNode trisNode = FindChild(meshNode, "triangles");
                if (trisNode != null)
                {
                    foreach (XmlNode tNode in trisNode.ChildNodes)
                    {
                        if (tNode.LocalName != "triangle") continue;
                        int v1 = ParseInt(GetAttr(tNode, "v1"));
                        int v2 = ParseInt(GetAttr(tNode, "v2"));
                        int v3 = ParseInt(GetAttr(tNode, "v3"));
                        string tPid = GetAttr(tNode, "pid");
                        string tP1 = GetAttr(tNode, "p1");
                        int matIdx = !string.IsNullOrEmpty(tPid) ? ResolveMaterial(baseMatGroups, tPid, tP1) : defaultMat;
                        mesh.Triangles.Add(new Triangle(v1, v2, v3, matIdx));
                    }
                }

                if (!string.IsNullOrEmpty(id))
                    objectsById[id] = mesh;
            }

            // Use <build> items if present (supporting transforms)
            XmlNodeList itemNodes = doc.GetElementsByTagName("item");
            if (itemNodes.Count > 0)
            {
                foreach (XmlNode itemNode in itemNodes)
                {
                    string objId = GetAttr(itemNode, "objectid");
                    MeshObject src;
                    if (!string.IsNullOrEmpty(objId) && objectsById.TryGetValue(objId, out src))
                    {
                        MeshObject copy = CloneMesh(src);
                        string tf = GetAttr(itemNode, "transform");
                        if (!string.IsNullOrEmpty(tf))
                            Apply3MfTransform(copy, tf, inv);
                        scene.Objects.Add(copy);
                    }
                }
            }

            if (scene.Objects.Count == 0)
            {
                foreach (KeyValuePair<string, MeshObject> kv in objectsById)
                    scene.Objects.Add(kv.Value);
            }
        }

        private static MeshObject CloneMesh(MeshObject src)
        {
            MeshObject m = new MeshObject();
            m.Name = src.Name;
            m.Vertices.AddRange(src.Vertices);
            m.UVs.AddRange(src.UVs);
            m.Triangles.AddRange(src.Triangles);
            return m;
        }

        private static void Apply3MfTransform(MeshObject mesh, string transformStr, CultureInfo inv)
        {
            string[] parts = transformStr.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 12) return;
            double[] m = new double[12];
            for (int i = 0; i < 12; i++)
                m[i] = ParseDouble(parts[i], inv);

            // 3MF 4x3 row-vector transform:
            // x' = x*m00 + y*m10 + z*m20 + m30
            // y' = x*m01 + y*m11 + z*m21 + m31
            // z' = x*m02 + y*m12 + z*m22 + m32
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                Vec3 v = mesh.Vertices[i];
                double nx = v.X * m[0] + v.Y * m[3] + v.Z * m[6] + m[9];
                double ny = v.X * m[1] + v.Y * m[4] + v.Z * m[7] + m[10];
                double nz = v.X * m[2] + v.Y * m[5] + v.Z * m[8] + m[11];
                mesh.Vertices[i] = new Vec3(nx, ny, nz);
            }
        }

        private static int ResolveMaterial(Dictionary<string, List<int>> groups, string pid, string pindex)
        {
            if (string.IsNullOrEmpty(pid) || string.IsNullOrEmpty(pindex)) return -1;
            List<int> list;
            int idx;
            if (groups.TryGetValue(pid, out list) && int.TryParse(pindex, out idx) && idx >= 0 && idx < list.Count)
                return list[idx];
            return -1;
        }

        private static XmlNode FindChild(XmlNode parent, string localName)
        {
            foreach (XmlNode child in parent.ChildNodes)
            {
                if (child.LocalName == localName) return child;
            }
            return null;
        }

        private static string GetAttr(XmlNode node, string name)
        {
            if (node.Attributes == null) return null;
            XmlAttribute a = node.Attributes[name];
            return a != null ? a.Value : null;
        }

        private static double ParseDouble(string s, CultureInfo inv)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, inv, out v) ? v : 0.0;
        }

        private static int ParseInt(string s)
        {
            int v;
            return int.TryParse(s, out v) ? v : 0;
        }

        private static ColorRgba ParseHexColor(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return ColorRgba.DefaultGray;
            hex = hex.Trim().TrimStart('#');
            try
            {
                if (hex.Length == 6)
                {
                    byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                    return new ColorRgba(r, g, b, 255);
                }
                if (hex.Length == 8)
                {
                    byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                    byte a = Convert.ToByte(hex.Substring(6, 2), 16);
                    return new ColorRgba(r, g, b, a);
                }
            }
            catch { }
            return ColorRgba.DefaultGray;
        }
    }
}
