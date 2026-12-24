using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Formats
{
    /// <summary>
    /// Writes binary Autodesk 3D Studio (.3ds) files (used in reverse 3MF -> 3DS swap mode).
    /// Automatically splits meshes exceeding the 65,535-vertex/face 16-bit 3DS limit into sub-objects.
    /// </summary>
    public static class ThreeDsWriter
    {
        private const int MAX_U16 = 65000;

        public static void Write(Scene3D scene, string outputPath)
        {
            if (scene == null) throw new ArgumentNullException("scene");
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            byte[] editorPayload = BuildEditorPayload(scene);
            byte[] editorChunk = WrapChunk(0x3D3D, editorPayload);
            byte[] mainChunk = WrapChunk(0x4D4D, editorChunk);

            File.WriteAllBytes(outputPath, mainChunk);
        }

        private static byte[] BuildEditorPayload(Scene3D scene)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                // Master scale = 1.0
                byte[] scaleData = BitConverter.GetBytes(1.0f);
                WriteBytes(ms, WrapChunk(0x0100, scaleData));

                // Materials
                for (int i = 0; i < scene.Materials.Count; i++)
                {
                    WriteBytes(ms, BuildMaterialChunk(scene.Materials[i]));
                }

                // Objects (split if needed to respect 16-bit 3DS index limit)
                for (int i = 0; i < scene.Objects.Count; i++)
                {
                    List<MeshObject> parts = SplitFor3DsLimit(scene.Objects[i]);
                    for (int p = 0; p < parts.Count; p++)
                    {
                        WriteBytes(ms, BuildObjectChunk(parts[p], scene.Materials));
                    }
                }

                return ms.ToArray();
            }
        }

        private static List<MeshObject> SplitFor3DsLimit(MeshObject src)
        {
            List<MeshObject> result = new List<MeshObject>();
            if (src.Vertices.Count <= MAX_U16 && src.Triangles.Count <= MAX_U16)
            {
                result.Add(src);
                return result;
            }

            // Split by triangle batches, re-indexing vertices per batch
            int partIndex = 1;
            int triStart = 0;
            while (triStart < src.Triangles.Count)
            {
                MeshObject sub = new MeshObject();
                sub.Name = (src.Name ?? "Obj") + "_" + partIndex;
                Dictionary<int, int> remap = new Dictionary<int, int>();

                while (triStart < src.Triangles.Count && sub.Triangles.Count < MAX_U16 && sub.Vertices.Count < MAX_U16 - 3)
                {
                    Triangle t = src.Triangles[triStart++];
                    int a = RemapVert(src, sub, remap, t.V0);
                    int b = RemapVert(src, sub, remap, t.V1);
                    int c = RemapVert(src, sub, remap, t.V2);
                    sub.Triangles.Add(new Triangle(a, b, c, t.MaterialIndex));
                }

                result.Add(sub);
                partIndex++;
            }
            return result;
        }

        private static int RemapVert(MeshObject src, MeshObject dst, Dictionary<int, int> remap, int oldIdx)
        {
            int newIdx;
            if (!remap.TryGetValue(oldIdx, out newIdx))
            {
                newIdx = dst.Vertices.Count;
                dst.Vertices.Add(src.Vertices[oldIdx]);
                if (src.UVs.Count == src.Vertices.Count)
                    dst.UVs.Add(src.UVs[oldIdx]);
                remap[oldIdx] = newIdx;
            }
            return newIdx;
        }

        private static byte[] BuildMaterialChunk(MaterialInfo mat)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                // 0xA000 Material Name
                WriteBytes(ms, WrapChunk(0xA000, ToCString(mat.Name ?? "Material")));

                // 0xA020 Diffuse Color -> 0x0011 RGB24
                byte[] rgb = new byte[] { mat.DiffuseColor.R, mat.DiffuseColor.G, mat.DiffuseColor.B };
                WriteBytes(ms, WrapChunk(0xA020, WrapChunk(0x0011, rgb)));

                return WrapChunk(0xAFFF, ms.ToArray());
            }
        }

        private static byte[] BuildObjectChunk(MeshObject obj, List<MaterialInfo> materials)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                string safeName = string.IsNullOrEmpty(obj.Name) ? "Object" : obj.Name;
                if (safeName.Length > 32) safeName = safeName.Substring(0, 32);
                WriteBytes(ms, ToCString(safeName));
                WriteBytes(ms, BuildTriMeshChunk(obj, materials));
                return WrapChunk(0x4000, ms.ToArray());
            }
        }

        private static byte[] BuildTriMeshChunk(MeshObject obj, List<MaterialInfo> materials)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                // 0x4110 Vertices
                using (MemoryStream vms = new MemoryStream())
                using (BinaryWriter bw = new BinaryWriter(vms))
                {
                    bw.Write((ushort)obj.Vertices.Count);
                    for (int i = 0; i < obj.Vertices.Count; i++)
                    {
                        bw.Write((float)obj.Vertices[i].X);
                        bw.Write((float)obj.Vertices[i].Y);
                        bw.Write((float)obj.Vertices[i].Z);
                    }
                    WriteBytes(ms, WrapChunk(0x4110, vms.ToArray()));
                }

                // 0x4140 UVs (if present)
                if (obj.UVs != null && obj.UVs.Count == obj.Vertices.Count)
                {
                    using (MemoryStream uvms = new MemoryStream())
                    using (BinaryWriter bw = new BinaryWriter(uvms))
                    {
                        bw.Write((ushort)obj.UVs.Count);
                        for (int i = 0; i < obj.UVs.Count; i++)
                        {
                            bw.Write((float)obj.UVs[i].U);
                            bw.Write((float)obj.UVs[i].V);
                        }
                        WriteBytes(ms, WrapChunk(0x4140, uvms.ToArray()));
                    }
                }

                // 0x4120 Faces + 0x4130 Face Material Groups
                using (MemoryStream fms = new MemoryStream())
                using (BinaryWriter bw = new BinaryWriter(fms))
                {
                    bw.Write((ushort)obj.Triangles.Count);
                    Dictionary<int, List<ushort>> matGroups = new Dictionary<int, List<ushort>>();
                    for (int i = 0; i < obj.Triangles.Count; i++)
                    {
                        Triangle t = obj.Triangles[i];
                        bw.Write((ushort)t.V0);
                        bw.Write((ushort)t.V1);
                        bw.Write((ushort)t.V2);
                        bw.Write((ushort)7); // visible edges flags

                        if (t.MaterialIndex >= 0 && t.MaterialIndex < materials.Count)
                        {
                            List<ushort> list;
                            if (!matGroups.TryGetValue(t.MaterialIndex, out list))
                            {
                                list = new List<ushort>();
                                matGroups[t.MaterialIndex] = list;
                            }
                            list.Add((ushort)i);
                        }
                    }

                    foreach (KeyValuePair<int, List<ushort>> kv in matGroups)
                    {
                        using (MemoryStream mms = new MemoryStream())
                        using (BinaryWriter mbw = new BinaryWriter(mms))
                        {
                            mbw.Write(ToCString(materials[kv.Key].Name ?? ("Mat_" + kv.Key)));
                            mbw.Write((ushort)kv.Value.Count);
                            for (int k = 0; k < kv.Value.Count; k++)
                                mbw.Write(kv.Value[k]);
                            bw.Write(WrapChunk(0x4130, mms.ToArray()));
                        }
                    }

                    WriteBytes(ms, WrapChunk(0x4120, fms.ToArray()));
                }

                return WrapChunk(0x4100, ms.ToArray());
            }
        }

        private static byte[] WrapChunk(ushort id, byte[] payload)
        {
            byte[] buf = new byte[6 + payload.Length];
            BitConverter.GetBytes(id).CopyTo(buf, 0);
            BitConverter.GetBytes((uint)buf.Length).CopyTo(buf, 2);
            Buffer.BlockCopy(payload, 0, buf, 6, payload.Length);
            return buf;
        }

        private static byte[] ToCString(string s)
        {
            byte[] raw = Encoding.GetEncoding(1252).GetBytes(s ?? "");
            byte[] res = new byte[raw.Length + 1];
            Buffer.BlockCopy(raw, 0, res, 0, raw.Length);
            res[raw.Length] = 0;
            return res;
        }

        private static void WriteBytes(Stream s, byte[] data)
        {
            s.Write(data, 0, data.Length);
        }
    }
}
