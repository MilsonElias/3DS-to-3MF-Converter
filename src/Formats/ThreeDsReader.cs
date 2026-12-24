using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Formats
{
    /// <summary>
    /// High-performance binary Autodesk 3D Studio (.3ds) parser.
    /// Reads meshes, vertices, faces, UV texture coordinates, materials, colors,
    /// texture references, local coordinate frames, and master scale.
    /// </summary>
    public static class ThreeDsReader
    {
        private const ushort CHUNK_MAIN = 0x4D4D;
        private const ushort CHUNK_EDITOR = 0x3D3D;
        private const ushort CHUNK_MASTER_SCALE = 0x0100;
        private const ushort CHUNK_OBJECT = 0x4000;
        private const ushort CHUNK_TRIMESH = 0x4100;
        private const ushort CHUNK_VERTICES = 0x4110;
        private const ushort CHUNK_FACES = 0x4120;
        private const ushort CHUNK_FACE_MAT = 0x4130;
        private const ushort CHUNK_UVS = 0x4140;
        private const ushort CHUNK_LOCAL_MATRIX = 0x4160;

        private const ushort CHUNK_MATERIAL = 0xAFFF;
        private const ushort CHUNK_MAT_NAME = 0xA000;
        private const ushort CHUNK_MAT_DIFFUSE = 0xA020;
        private const ushort CHUNK_MAT_TRANSPARENCY = 0xA050;
        private const ushort CHUNK_MAT_TEXMAP1 = 0xA200;
        private const ushort CHUNK_MAT_MAP_FILENAME = 0xA300;
        private const ushort CHUNK_MAT_MAP_VSCALE = 0xA354;
        private const ushort CHUNK_MAT_MAP_USCALE = 0xA356;
        private const ushort CHUNK_MAT_MAP_UOFFSET = 0xA358;
        private const ushort CHUNK_MAT_MAP_VOFFSET = 0xA35A;

        private const ushort CHUNK_COLOR_FLOAT = 0x0010;
        private const ushort CHUNK_COLOR_BYTE = 0x0011;
        private const ushort CHUNK_COLOR_LIN_BYTE = 0x0012;
        private const ushort CHUNK_COLOR_LIN_FLOAT = 0x0013;
        private const ushort CHUNK_INT_PERCENT = 0x0030;
        private const ushort CHUNK_FLOAT_PERCENT = 0x0031;

        public static Scene3D Read(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Arquivo 3DS não encontrado.", filePath);

            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Scene3D scene = ReadStream(fs, filePath);
                return scene;
            }
        }

        public static Scene3D ReadStream(Stream stream, string sourcePath)
        {
            Scene3D scene = new Scene3D();
            scene.SourcePath = sourcePath;

            long fileLength = stream.Length;
            if (fileLength < 6)
                throw new InvalidDataException("Arquivo muito pequeno para ser um arquivo 3DS válido.");

            using (BinaryReader reader = new BinaryReader(stream, Encoding.GetEncoding(1252), true))
            {
                ushort mainId = reader.ReadUInt16();
                uint mainLen = reader.ReadUInt32();

                if (mainId != CHUNK_MAIN)
                    throw new InvalidDataException(string.Format("Cabeçalho 3DS inválido (esperado 0x4D4D, encontrado 0x{0:X4}).", mainId));

                long mainEnd = Math.Min(fileLength, (long)mainLen);
                if (mainEnd < 6) mainEnd = fileLength;

                // Map material name -> index (resolved after reading all chunks so order doesn't matter)
                List<PendingFaceMat> pendingFaceMats = new List<PendingFaceMat>();

                ParseChunks(reader, mainEnd, scene, pendingFaceMats);

                // Build material lookup (case-insensitive)
                Dictionary<string, int> matLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < scene.Materials.Count; i++)
                {
                    string key = scene.Materials[i].Name ?? "";
                    if (!matLookup.ContainsKey(key))
                        matLookup[key] = i;
                }

                // Resolve face material assignments
                for (int i = 0; i < pendingFaceMats.Count; i++)
                {
                    PendingFaceMat pfm = pendingFaceMats[i];
                    int matIdx;
                    if (matLookup.TryGetValue(pfm.MaterialName, out matIdx))
                    {
                        MeshObject obj = pfm.TargetObject;
                        for (int k = 0; k < pfm.FaceIndices.Length; k++)
                        {
                            int fIdx = pfm.FaceIndices[k];
                            if (fIdx >= 0 && fIdx < obj.Triangles.Count)
                            {
                                Triangle t = obj.Triangles[fIdx];
                                t.MaterialIndex = matIdx;
                                obj.Triangles[fIdx] = t;
                            }
                        }
                    }
                }
            }

            if (scene.Objects.Count == 0)
                scene.Warnings.Add("Nenhuma malha triangular (0x4100) encontrada no arquivo 3DS.");

            return scene;
        }

        private class PendingFaceMat
        {
            public MeshObject TargetObject;
            public string MaterialName;
            public ushort[] FaceIndices;
        }

        private static void ParseChunks(BinaryReader reader, long endPos, Scene3D scene, List<PendingFaceMat> pendingFaceMats)
        {
            while (reader.BaseStream.Position + 6 <= endPos)
            {
                long chunkStart = reader.BaseStream.Position;
                ushort chunkId = reader.ReadUInt16();
                uint chunkLen = reader.ReadUInt32();

                if (chunkLen < 6)
                {
                    scene.Warnings.Add(string.Format("Chunk 0x{0:X4} com tamanho inválido ({1}) ignorado.", chunkId, chunkLen));
                    break;
                }

                long chunkEnd = chunkStart + chunkLen;
                if (chunkEnd > endPos)
                    chunkEnd = endPos;

                switch (chunkId)
                {
                    case CHUNK_EDITOR:
                        ParseEditorChunk(reader, chunkEnd, scene, pendingFaceMats);
                        break;

                    default:
                        reader.BaseStream.Position = chunkEnd;
                        break;
                }

                if (reader.BaseStream.Position < chunkEnd)
                    reader.BaseStream.Position = chunkEnd;
            }
        }

        private static void ParseEditorChunk(BinaryReader reader, long endPos, Scene3D scene, List<PendingFaceMat> pendingFaceMats)
        {
            while (reader.BaseStream.Position + 6 <= endPos)
            {
                long chunkStart = reader.BaseStream.Position;
                ushort chunkId = reader.ReadUInt16();
                uint chunkLen = reader.ReadUInt32();

                if (chunkLen < 6) break;
                long chunkEnd = Math.Min(endPos, chunkStart + chunkLen);

                switch (chunkId)
                {
                    case CHUNK_MASTER_SCALE:
                        if (reader.BaseStream.Position + 4 <= chunkEnd)
                        {
                            float ms = reader.ReadSingle();
                            if (!float.IsNaN(ms) && !float.IsInfinity(ms) && ms > 0f)
                                scene.MasterScale = ms;
                        }
                        break;

                    case CHUNK_MATERIAL:
                        MaterialInfo mat = ParseMaterialChunk(reader, chunkEnd);
                        scene.Materials.Add(mat);
                        break;

                    case CHUNK_OBJECT:
                        ParseObjectChunk(reader, chunkEnd, scene, pendingFaceMats);
                        break;

                    default:
                        reader.BaseStream.Position = chunkEnd;
                        break;
                }

                if (reader.BaseStream.Position < chunkEnd)
                    reader.BaseStream.Position = chunkEnd;
            }
        }

        private static void ParseObjectChunk(BinaryReader reader, long endPos, Scene3D scene, List<PendingFaceMat> pendingFaceMats)
        {
            string objName = ReadCString(reader, endPos);
            if (string.IsNullOrEmpty(objName))
                objName = "Object_" + (scene.Objects.Count + 1);

            while (reader.BaseStream.Position + 6 <= endPos)
            {
                long chunkStart = reader.BaseStream.Position;
                ushort chunkId = reader.ReadUInt16();
                uint chunkLen = reader.ReadUInt32();

                if (chunkLen < 6) break;
                long chunkEnd = Math.Min(endPos, chunkStart + chunkLen);

                if (chunkId == CHUNK_TRIMESH)
                {
                    MeshObject mesh = ParseTriMeshChunk(reader, chunkEnd, objName, pendingFaceMats);
                    if (mesh.Vertices.Count > 0 && mesh.Triangles.Count > 0)
                    {
                        scene.Objects.Add(mesh);
                    }
                }
                else
                {
                    reader.BaseStream.Position = chunkEnd;
                }

                if (reader.BaseStream.Position < chunkEnd)
                    reader.BaseStream.Position = chunkEnd;
            }
        }

        private static MeshObject ParseTriMeshChunk(BinaryReader reader, long endPos, string name, List<PendingFaceMat> pendingFaceMats)
        {
            MeshObject mesh = new MeshObject();
            mesh.Name = name;

            while (reader.BaseStream.Position + 6 <= endPos)
            {
                long chunkStart = reader.BaseStream.Position;
                ushort chunkId = reader.ReadUInt16();
                uint chunkLen = reader.ReadUInt32();

                if (chunkLen < 6) break;
                long chunkEnd = Math.Min(endPos, chunkStart + chunkLen);

                switch (chunkId)
                {
                    case CHUNK_VERTICES:
                        if (reader.BaseStream.Position + 2 <= chunkEnd)
                        {
                            ushort count = reader.ReadUInt16();
                            mesh.Vertices.Capacity = Math.Max(mesh.Vertices.Capacity, count);
                            for (int i = 0; i < count && reader.BaseStream.Position + 12 <= chunkEnd; i++)
                            {
                                float x = reader.ReadSingle();
                                float y = reader.ReadSingle();
                                float z = reader.ReadSingle();
                                mesh.Vertices.Add(new Vec3(x, y, z));
                            }
                        }
                        break;

                    case CHUNK_UVS:
                        if (reader.BaseStream.Position + 2 <= chunkEnd)
                        {
                            ushort count = reader.ReadUInt16();
                            mesh.UVs.Capacity = Math.Max(mesh.UVs.Capacity, count);
                            for (int i = 0; i < count && reader.BaseStream.Position + 8 <= chunkEnd; i++)
                            {
                                float u = reader.ReadSingle();
                                float v = reader.ReadSingle();
                                mesh.UVs.Add(new Vec2(u, v));
                            }
                        }
                        break;

                    case CHUNK_FACES:
                        if (reader.BaseStream.Position + 2 <= chunkEnd)
                        {
                            ushort count = reader.ReadUInt16();
                            mesh.Triangles.Capacity = Math.Max(mesh.Triangles.Capacity, count);
                            for (int i = 0; i < count && reader.BaseStream.Position + 8 <= chunkEnd; i++)
                            {
                                ushort v0 = reader.ReadUInt16();
                                ushort v1 = reader.ReadUInt16();
                                ushort v2 = reader.ReadUInt16();
                                reader.ReadUInt16(); // face flags
                                mesh.Triangles.Add(new Triangle(v0, v1, v2, -1));
                            }

                            // Sub-chunks inside CHUNK_FACES (e.g. CHUNK_FACE_MAT 0x4130)
                            while (reader.BaseStream.Position + 6 <= chunkEnd)
                            {
                                long subStart = reader.BaseStream.Position;
                                ushort subId = reader.ReadUInt16();
                                uint subLen = reader.ReadUInt32();
                                if (subLen < 6) break;
                                long subEnd = Math.Min(chunkEnd, subStart + subLen);

                                if (subId == CHUNK_FACE_MAT)
                                {
                                    string matName = ReadCString(reader, subEnd);
                                    if (reader.BaseStream.Position + 2 <= subEnd)
                                    {
                                        ushort fCount = reader.ReadUInt16();
                                        int maxReadable = (int)((subEnd - reader.BaseStream.Position) / 2);
                                        int actualCount = Math.Min(fCount, maxReadable);
                                        ushort[] indices = new ushort[actualCount];
                                        for (int k = 0; k < actualCount; k++)
                                            indices[k] = reader.ReadUInt16();

                                        PendingFaceMat pfm = new PendingFaceMat();
                                        pfm.TargetObject = mesh;
                                        pfm.MaterialName = matName;
                                        pfm.FaceIndices = indices;
                                        pendingFaceMats.Add(pfm);
                                    }
                                }

                                reader.BaseStream.Position = subEnd;
                            }
                        }
                        break;

                    case CHUNK_LOCAL_MATRIX:
                        if (reader.BaseStream.Position + 48 <= chunkEnd)
                        {
                            double[] mat = new double[12];
                            for (int i = 0; i < 12; i++)
                                mat[i] = reader.ReadSingle();
                            mesh.LocalMatrix = mat;
                        }
                        break;

                    default:
                        reader.BaseStream.Position = chunkEnd;
                        break;
                }

                if (reader.BaseStream.Position < chunkEnd)
                    reader.BaseStream.Position = chunkEnd;
            }

            return mesh;
        }

        private static MaterialInfo ParseMaterialChunk(BinaryReader reader, long endPos)
        {
            MaterialInfo mat = new MaterialInfo();

            while (reader.BaseStream.Position + 6 <= endPos)
            {
                long chunkStart = reader.BaseStream.Position;
                ushort chunkId = reader.ReadUInt16();
                uint chunkLen = reader.ReadUInt32();
                if (chunkLen < 6) break;
                long chunkEnd = Math.Min(endPos, chunkStart + chunkLen);

                switch (chunkId)
                {
                    case CHUNK_MAT_NAME:
                        mat.Name = ReadCString(reader, chunkEnd);
                        break;

                    case CHUNK_MAT_DIFFUSE:
                        ColorRgba? color = ParseColorChunk(reader, chunkEnd);
                        if (color.HasValue)
                            mat.DiffuseColor = color.Value;
                        break;

                    case CHUNK_MAT_TRANSPARENCY:
                        float? pct = ParsePercentChunk(reader, chunkEnd);
                        if (pct.HasValue)
                        {
                            float opacity = 1.0f - Math.Max(0f, Math.Min(1f, pct.Value / 100.0f));
                            mat.Opacity = opacity;
                            mat.DiffuseColor = new ColorRgba(
                                mat.DiffuseColor.R,
                                mat.DiffuseColor.G,
                                mat.DiffuseColor.B,
                                (byte)Math.Round(opacity * 255.0f));
                        }
                        break;

                    case CHUNK_MAT_TEXMAP1:
                        ParseTextureMapChunk(reader, chunkEnd, mat);
                        break;

                    default:
                        reader.BaseStream.Position = chunkEnd;
                        break;
                }

                if (reader.BaseStream.Position < chunkEnd)
                    reader.BaseStream.Position = chunkEnd;
            }

            if (string.IsNullOrEmpty(mat.Name))
                mat.Name = "Material";

            return mat;
        }

        private static void ParseTextureMapChunk(BinaryReader reader, long endPos, MaterialInfo mat)
        {
            while (reader.BaseStream.Position + 6 <= endPos)
            {
                long chunkStart = reader.BaseStream.Position;
                ushort chunkId = reader.ReadUInt16();
                uint chunkLen = reader.ReadUInt32();
                if (chunkLen < 6) break;
                long chunkEnd = Math.Min(endPos, chunkStart + chunkLen);

                switch (chunkId)
                {
                    case CHUNK_MAT_MAP_FILENAME:
                        mat.TextureFileName = ReadCString(reader, chunkEnd);
                        break;
                    case CHUNK_MAT_MAP_USCALE:
                        if (reader.BaseStream.Position + 4 <= chunkEnd) mat.UScale = reader.ReadSingle();
                        break;
                    case CHUNK_MAT_MAP_VSCALE:
                        if (reader.BaseStream.Position + 4 <= chunkEnd) mat.VScale = reader.ReadSingle();
                        break;
                    case CHUNK_MAT_MAP_UOFFSET:
                        if (reader.BaseStream.Position + 4 <= chunkEnd) mat.UOffset = reader.ReadSingle();
                        break;
                    case CHUNK_MAT_MAP_VOFFSET:
                        if (reader.BaseStream.Position + 4 <= chunkEnd) mat.VOffset = reader.ReadSingle();
                        break;
                }

                reader.BaseStream.Position = chunkEnd;
            }
        }

        private static ColorRgba? ParseColorChunk(BinaryReader reader, long endPos)
        {
            ColorRgba? result = null;
            while (reader.BaseStream.Position + 6 <= endPos)
            {
                long chunkStart = reader.BaseStream.Position;
                ushort chunkId = reader.ReadUInt16();
                uint chunkLen = reader.ReadUInt32();
                if (chunkLen < 6) break;
                long chunkEnd = Math.Min(endPos, chunkStart + chunkLen);

                if ((chunkId == CHUNK_COLOR_BYTE || chunkId == CHUNK_COLOR_LIN_BYTE) && reader.BaseStream.Position + 3 <= chunkEnd)
                {
                    byte r = reader.ReadByte();
                    byte g = reader.ReadByte();
                    byte b = reader.ReadByte();
                    // Prefer sRGB (0x0011) if already set, else accept linear
                    if (!result.HasValue || chunkId == CHUNK_COLOR_BYTE)
                        result = new ColorRgba(r, g, b, 255);
                }
                else if ((chunkId == CHUNK_COLOR_FLOAT || chunkId == CHUNK_COLOR_LIN_FLOAT) && reader.BaseStream.Position + 12 <= chunkEnd)
                {
                    float rf = reader.ReadSingle();
                    float gf = reader.ReadSingle();
                    float bf = reader.ReadSingle();
                    byte r = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(rf * 255.0f)));
                    byte g = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(gf * 255.0f)));
                    byte b = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(bf * 255.0f)));
                    if (!result.HasValue || chunkId == CHUNK_COLOR_FLOAT)
                        result = new ColorRgba(r, g, b, 255);
                }

                reader.BaseStream.Position = chunkEnd;
            }
            return result;
        }

        private static float? ParsePercentChunk(BinaryReader reader, long endPos)
        {
            while (reader.BaseStream.Position + 6 <= endPos)
            {
                long chunkStart = reader.BaseStream.Position;
                ushort chunkId = reader.ReadUInt16();
                uint chunkLen = reader.ReadUInt32();
                if (chunkLen < 6) break;
                long chunkEnd = Math.Min(endPos, chunkStart + chunkLen);

                if (chunkId == CHUNK_INT_PERCENT && reader.BaseStream.Position + 2 <= chunkEnd)
                {
                    short val = reader.ReadInt16();
                    reader.BaseStream.Position = chunkEnd;
                    return (float)val;
                }
                if (chunkId == CHUNK_FLOAT_PERCENT && reader.BaseStream.Position + 4 <= chunkEnd)
                {
                    float val = reader.ReadSingle();
                    reader.BaseStream.Position = chunkEnd;
                    return val;
                }

                reader.BaseStream.Position = chunkEnd;
            }
            return null;
        }

        private static string ReadCString(BinaryReader reader, long endPos)
        {
            List<byte> bytes = new List<byte>(64);
            while (reader.BaseStream.Position < endPos)
            {
                byte b = reader.ReadByte();
                if (b == 0) break;
                bytes.Add(b);
            }
            if (bytes.Count == 0) return string.Empty;
            return Encoding.GetEncoding(1252).GetString(bytes.ToArray());
        }
    }
}
