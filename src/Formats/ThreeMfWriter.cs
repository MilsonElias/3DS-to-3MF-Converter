using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Formats
{
    /// <summary>
    /// Writes standards-compliant 3MF (3D Manufacturing Format) OPC ZIP archives
    /// with Core Specification + Materials and Properties Extension (textures & colors),
    /// compatible with PrusaSlicer, Bambu Studio, OrcaSlicer, Cura, 3D Builder, Blender, and MeshLab.
    /// </summary>
    public static class ThreeMfWriter
    {
        private const string NS_CORE = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";
        private const string NS_MAT = "http://schemas.microsoft.com/3dmanufacturing/material/2015/02";
        private const string REL_MODEL = "http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel";
        private const string REL_TEXTURE = "http://schemas.microsoft.com/3dmanufacturing/2013/01/3dtexture";
        private const string REL_THUMBNAIL = "http://schemas.openxmlformats.org/package/2006/relationships/metadata/thumbnail";

        public static void Write(Scene3D scene, string outputPath, ConversionOptions options)
        {
            Write(scene, outputPath, options, null);
        }

        public static void Write(Scene3D scene, string outputPath, ConversionOptions options, byte[] thumbnailPngBytes)
        {
            if (scene == null) throw new ArgumentNullException("scene");
            if (string.IsNullOrEmpty(outputPath)) throw new ArgumentNullException("outputPath");
            if (options == null) options = new ConversionOptions();

            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            // Determine which materials actually have embedded textures
            List<EmbeddedTexture> embeddedTextures = new List<EmbeddedTexture>();
            Dictionary<int, EmbeddedTexture> matIndexToTex = new Dictionary<int, EmbeddedTexture>();

            if (options.IncludeTextures && scene.Materials != null)
            {
                for (int i = 0; i < scene.Materials.Count; i++)
                {
                    MaterialInfo m = scene.Materials[i];
                    if (m.TexturePngOrJpgBytes != null && m.TexturePngOrJpgBytes.Length > 0)
                    {
                        EmbeddedTexture et = new EmbeddedTexture();
                        et.MaterialIndex = i;
                        et.Bytes = m.TexturePngOrJpgBytes;
                        et.ContentType = string.IsNullOrEmpty(m.TextureContentType) ? "image/png" : m.TextureContentType;
                        et.Extension = string.IsNullOrEmpty(m.TextureExtension) ? ".png" : m.TextureExtension;
                        et.PackagePath = "/3D/Textures/tex_" + (embeddedTextures.Count + 1) + et.Extension;
                        et.ZipEntryPath = "3D/Textures/tex_" + (embeddedTextures.Count + 1) + et.Extension;
                        et.RelId = "reltex" + (embeddedTextures.Count + 1);
                        embeddedTextures.Add(et);
                        matIndexToTex[i] = et;
                    }
                }
            }

            bool hasThumb = (thumbnailPngBytes != null && thumbnailPngBytes.Length > 0);
            bool hasPng = hasThumb;
            bool hasJpg = false;
            for (int i = 0; i < embeddedTextures.Count; i++)
            {
                if (embeddedTextures[i].Extension == ".png") hasPng = true;
                else if (embeddedTextures[i].Extension == ".jpg" || embeddedTextures[i].Extension == ".jpeg") hasJpg = true;
            }

            if (File.Exists(outputPath))
                File.Delete(outputPath);

            using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8))
            {
                // 1. [Content_Types].xml
                WriteStringEntry(zip, "[Content_Types].xml", BuildContentTypesXml(hasPng, hasJpg));

                // 2. _rels/.rels (includes standard OPC thumbnail relationship for Windows Explorer & slicers!)
                WriteStringEntry(zip, "_rels/.rels", BuildRootRelsXml(hasThumb));

                // 2b. Metadata/thumbnail.png (displayed as file thumbnail in Windows 10/11 Explorer & slicers)
                if (hasThumb)
                {
                    ZipArchiveEntry thumbEntry = zip.CreateEntry("Metadata/thumbnail.png", CompressionLevel.NoCompression);
                    using (Stream ts = thumbEntry.Open())
                    {
                        ts.Write(thumbnailPngBytes, 0, thumbnailPngBytes.Length);
                    }
                }

                // 3. Textures & 3D/_rels/3dmodel.model.rels (if any textures exist)
                if (embeddedTextures.Count > 0)
                {
                    WriteStringEntry(zip, "3D/_rels/3dmodel.model.rels", BuildModelRelsXml(embeddedTextures));
                    for (int i = 0; i < embeddedTextures.Count; i++)
                    {
                        EmbeddedTexture et = embeddedTextures[i];
                        ZipArchiveEntry texEntry = zip.CreateEntry(et.ZipEntryPath, CompressionLevel.NoCompression);
                        using (Stream s = texEntry.Open())
                        {
                            s.Write(et.Bytes, 0, et.Bytes.Length);
                        }
                    }
                }

                // 4. 3D/3dmodel.model (streamed directly to ZIP to keep memory footprint low even for huge models)
                ZipArchiveEntry modelEntry = zip.CreateEntry("3D/3dmodel.model", CompressionLevel.Optimal);
                using (Stream modelStream = modelEntry.Open())
                {
                    WriteModelXml(modelStream, scene, options, embeddedTextures, matIndexToTex);
                }
            }
        }

        private class EmbeddedTexture
        {
            public int MaterialIndex;
            public int TextureResourceId;
            public string PackagePath;
            public string ZipEntryPath;
            public string ContentType;
            public string Extension;
            public string RelId;
            public byte[] Bytes;
        }

        private static void WriteStringEntry(ZipArchive zip, string entryName, string content)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using (Stream s = entry.Open())
            using (StreamWriter sw = new StreamWriter(s, new UTF8Encoding(false)))
            {
                sw.Write(content);
            }
        }

        private static string BuildContentTypesXml(bool hasPng, bool hasJpg)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">\n");
            sb.Append("  <Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\" />\n");
            sb.Append("  <Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\" />\n");
            if (hasPng)
                sb.Append("  <Default Extension=\"png\" ContentType=\"image/png\" />\n");
            if (hasJpg)
                sb.Append("  <Default Extension=\"jpg\" ContentType=\"image/jpeg\" />\n");
            sb.Append("</Types>\n");
            return sb.ToString();
        }

        private static string BuildRootRelsXml(bool includeThumbnail)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">\n");
            sb.Append("  <Relationship Target=\"/3D/3dmodel.model\" Id=\"rel0\" Type=\"" + REL_MODEL + "\" />\n");
            if (includeThumbnail)
                sb.Append("  <Relationship Target=\"/Metadata/thumbnail.png\" Id=\"rel1\" Type=\"" + REL_THUMBNAIL + "\" />\n");
            sb.Append("</Relationships>\n");
            return sb.ToString();
        }

        private static string BuildModelRelsXml(List<EmbeddedTexture> textures)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">\n");
            for (int i = 0; i < textures.Count; i++)
            {
                EmbeddedTexture t = textures[i];
                sb.Append("  <Relationship Target=\"");
                sb.Append(t.PackagePath);
                sb.Append("\" Id=\"");
                sb.Append(t.RelId);
                sb.Append("\" Type=\"");
                sb.Append(REL_TEXTURE);
                sb.Append("\" />\n");
            }
            sb.Append("</Relationships>\n");
            return sb.ToString();
        }

        private static void WriteModelXml(
            Stream stream,
            Scene3D scene,
            ConversionOptions options,
            List<EmbeddedTexture> embeddedTextures,
            Dictionary<int, EmbeddedTexture> matIndexToTex)
        {
            bool useBaseMaterials = options.IncludeMaterialsAndColors && scene.Materials != null && scene.Materials.Count > 0;
            bool useTextures = embeddedTextures.Count > 0;

            XmlWriterSettings settings = new XmlWriterSettings();
            settings.Encoding = new UTF8Encoding(false);
            settings.Indent = true;
            settings.IndentChars = "  ";
            settings.NewLineChars = "\n";

            string unit = string.IsNullOrEmpty(options.Unit) ? "millimeter" : options.Unit;
            CultureInfo inv = CultureInfo.InvariantCulture;

            using (XmlWriter w = XmlWriter.Create(stream, settings))
            {
                w.WriteStartDocument();
                w.WriteStartElement("model", NS_CORE);
                w.WriteAttributeString("unit", unit);
                w.WriteAttributeString("xml", "lang", null, "en-US");
                if (useTextures)
                {
                    w.WriteAttributeString("xmlns", "m", null, NS_MAT);
                }

                // Metadata
                WriteMetadata(w, "Application", "3DS to 3MF Local Converter");
                WriteMetadata(w, "CreationDate", DateTime.UtcNow.ToString("yyyy-MM-dd", inv));
                if (!string.IsNullOrEmpty(scene.SourcePath))
                    WriteMetadata(w, "Title", Path.GetFileNameWithoutExtension(scene.SourcePath));

                w.WriteStartElement("resources", NS_CORE);

                int nextResourceId = 1;
                int baseMaterialsId = -1;

                // Write <basematerials>
                if (useBaseMaterials)
                {
                    baseMaterialsId = nextResourceId++;
                    w.WriteStartElement("basematerials", NS_CORE);
                    w.WriteAttributeString("id", baseMaterialsId.ToString(inv));
                    for (int i = 0; i < scene.Materials.Count; i++)
                    {
                        MaterialInfo m = scene.Materials[i];
                        w.WriteStartElement("base", NS_CORE);
                        w.WriteAttributeString("name", string.IsNullOrEmpty(m.Name) ? ("Material_" + i) : SanitizeXmlText(m.Name));
                        w.WriteAttributeString("displaycolor", m.DiffuseColor.To3MfHex());
                        w.WriteEndElement();
                    }
                    w.WriteEndElement();
                }

                // Write <m:texture2d> resources
                if (useTextures)
                {
                    for (int i = 0; i < embeddedTextures.Count; i++)
                    {
                        EmbeddedTexture et = embeddedTextures[i];
                        et.TextureResourceId = nextResourceId++;
                        w.WriteStartElement("m", "texture2d", NS_MAT);
                        w.WriteAttributeString("id", et.TextureResourceId.ToString(inv));
                        w.WriteAttributeString("path", et.PackagePath);
                        w.WriteAttributeString("contenttype", et.ContentType);
                        w.WriteAttributeString("tilestyleu", "wrap");
                        w.WriteAttributeString("tilestylev", "wrap");
                        w.WriteEndElement();
                    }
                }

                // Build per-object texture2dgroups if needed, and track object IDs
                List<int> builtObjectIds = new List<int>();

                for (int objIdx = 0; objIdx < scene.Objects.Count; objIdx++)
                {
                    MeshObject obj = scene.Objects[objIdx];
                    if (obj.Vertices.Count == 0 || obj.Triangles.Count == 0)
                        continue;

                    bool objHasUVs = useTextures && obj.UVs != null && obj.UVs.Count == obj.Vertices.Count;

                    // Map materialIndex -> tex2dgroup id for this object
                    Dictionary<int, int> matToTexGroupId = new Dictionary<int, int>();
                    if (objHasUVs)
                    {
                        HashSet<int> usedTexMats = new HashSet<int>();
                        for (int t = 0; t < obj.Triangles.Count; t++)
                        {
                            int mi = obj.Triangles[t].MaterialIndex;
                            if (mi >= 0 && matIndexToTex.ContainsKey(mi))
                                usedTexMats.Add(mi);
                        }

                        foreach (int mi in usedTexMats)
                        {
                            EmbeddedTexture et = matIndexToTex[mi];
                            MaterialInfo matInfo = scene.Materials[mi];
                            int groupId = nextResourceId++;
                            matToTexGroupId[mi] = groupId;

                            w.WriteStartElement("m", "texture2dgroup", NS_MAT);
                            w.WriteAttributeString("id", groupId.ToString(inv));
                            w.WriteAttributeString("texid", et.TextureResourceId.ToString(inv));

                            for (int v = 0; v < obj.UVs.Count; v++)
                            {
                                double u = obj.UVs[v].U * matInfo.UScale + matInfo.UOffset;
                                double vv = obj.UVs[v].V * matInfo.VScale + matInfo.VOffset;
                                if (double.IsNaN(u) || double.IsInfinity(u)) u = 0;
                                if (double.IsNaN(vv) || double.IsInfinity(vv)) vv = 0;
                                w.WriteStartElement("m", "tex2coord", NS_MAT);
                                w.WriteAttributeString("u", FormatCoord(u, inv));
                                w.WriteAttributeString("v", FormatCoord(vv, inv));
                                w.WriteEndElement();
                            }

                            w.WriteEndElement();
                        }
                    }

                    int objectId = nextResourceId++;
                    builtObjectIds.Add(objectId);

                    w.WriteStartElement("object", NS_CORE);
                    w.WriteAttributeString("id", objectId.ToString(inv));
                    w.WriteAttributeString("name", string.IsNullOrEmpty(obj.Name) ? ("Object_" + (objIdx + 1)) : SanitizeXmlText(obj.Name));
                    w.WriteAttributeString("type", "model");

                    w.WriteStartElement("mesh", NS_CORE);

                    // Vertices
                    w.WriteStartElement("vertices", NS_CORE);
                    for (int v = 0; v < obj.Vertices.Count; v++)
                    {
                        Vec3 p = obj.Vertices[v];
                        w.WriteStartElement("vertex", NS_CORE);
                        w.WriteAttributeString("x", FormatCoord(p.X, inv));
                        w.WriteAttributeString("y", FormatCoord(p.Y, inv));
                        w.WriteAttributeString("z", FormatCoord(p.Z, inv));
                        w.WriteEndElement();
                    }
                    w.WriteEndElement(); // </vertices>

                    // Triangles
                    w.WriteStartElement("triangles", NS_CORE);
                    for (int t = 0; t < obj.Triangles.Count; t++)
                    {
                        Triangle tri = obj.Triangles[t];
                        w.WriteStartElement("triangle", NS_CORE);
                        w.WriteAttributeString("v1", tri.V0.ToString(inv));
                        w.WriteAttributeString("v2", tri.V1.ToString(inv));
                        w.WriteAttributeString("v3", tri.V2.ToString(inv));

                        int texGroupId;
                        if (objHasUVs && tri.MaterialIndex >= 0 && matToTexGroupId.TryGetValue(tri.MaterialIndex, out texGroupId))
                        {
                            w.WriteAttributeString("pid", texGroupId.ToString(inv));
                            w.WriteAttributeString("p1", tri.V0.ToString(inv));
                            w.WriteAttributeString("p2", tri.V1.ToString(inv));
                            w.WriteAttributeString("p3", tri.V2.ToString(inv));
                        }
                        else if (useBaseMaterials && tri.MaterialIndex >= 0 && tri.MaterialIndex < scene.Materials.Count)
                        {
                            w.WriteAttributeString("pid", baseMaterialsId.ToString(inv));
                            w.WriteAttributeString("p1", tri.MaterialIndex.ToString(inv));
                        }

                        w.WriteEndElement();
                    }
                    w.WriteEndElement(); // </triangles>

                    w.WriteEndElement(); // </mesh>
                    w.WriteEndElement(); // </object>
                }

                w.WriteEndElement(); // </resources>

                // <build>
                w.WriteStartElement("build", NS_CORE);
                for (int i = 0; i < builtObjectIds.Count; i++)
                {
                    w.WriteStartElement("item", NS_CORE);
                    w.WriteAttributeString("objectid", builtObjectIds[i].ToString(inv));
                    w.WriteEndElement();
                }
                w.WriteEndElement(); // </build>

                w.WriteEndElement(); // </model>
                w.WriteEndDocument();
            }
        }

        private static void WriteMetadata(XmlWriter w, string name, string value)
        {
            w.WriteStartElement("metadata", NS_CORE);
            w.WriteAttributeString("name", name);
            w.WriteString(SanitizeXmlText(value));
            w.WriteEndElement();
        }

        private static string FormatCoord(double v, CultureInfo inv)
        {
            if (Math.Abs(v) < 1e-12) return "0";
            return v.ToString("0.######", inv);
        }

        private static string SanitizeXmlText(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == 0x9 || c == 0xA || c == 0xD || (c >= 0x20 && c <= 0xD7FF) || (c >= 0xE000 && c <= 0xFFFD))
                    sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
