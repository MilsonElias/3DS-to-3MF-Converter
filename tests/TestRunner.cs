using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using ThreeDsToThreeMf.Formats;
using ThreeDsToThreeMf.Models;
using ThreeDsToThreeMf.Services;

namespace ThreeDsToThreeMf.Tests
{
    public static class TestRunner
    {
        public static int Main()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dforge_tests_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tempDir);

            try
            {
                Console.WriteLine("=== Bateria de Testes 3DForge (Impressao 3D) ===");

                // 1. Test 3DS (+ TGA texture + inverted cube + duplicate verts + degenerate face) -> 3MF
                string tgaPath = Path.Combine(tempDir, "brick.tga");
                WriteSampleTga(tgaPath, 4, 4);
                string sample3ds = Path.Combine(tempDir, "sample_model.3ds");
                WriteComplexTest3Ds(sample3ds, "brick.tga");

                ConversionOptions opt = new ConversionOptions(); // CenterOnPrintBed = true by default
                ConversionResult res3mf = ConversionService.ConvertFile(sample3ds, tempDir, OutputFormat.ThreeMf, opt);
                Assert(res3mf.Success, "3DS -> 3MF falhou: " + res3mf.ErrorMessage);
                Assert(res3mf.Scene.Stats.IsWatertight, "Malha reparada deveria ser estanque (watertight)!");
                Assert(res3mf.Scene.Stats.OpenBoundaryEdges == 0, "Esperadas 0 arestas abertas.");
                Assert(Math.Abs(res3mf.Scene.Stats.BoundsMin.Z) < 1e-4, "Esperado Z=0 na mesa.");
                Assert(res3mf.Scene.Stats.VolumeCm3 > 1.4 && res3mf.Scene.Stats.VolumeCm3 < 1.6,
                    "Volume esperado ~1.5 cm3 (cubo 10x10x10 = 1.0 + piramide 10x10x15/3 = 0.5), obtido: " + res3mf.Scene.Stats.VolumeCm3);
                Assert(res3mf.Scene.Stats.EmbeddedTextures == 1, "Esperada 1 textura TGA->PNG embutida.");
                Console.WriteLine(string.Format("[OK] 3DS -> 3MF (Estanque, Volume={0:0.00} cm3, Textura TGA->PNG).", res3mf.Scene.Stats.VolumeCm3));

                // 2. Test 3MF -> Binary STL -> 3MF round-trip + AutoResizeToTargetMm = 80 mm
                ConversionOptions stlOpt = new ConversionOptions();
                stlOpt.AutoResizeToTargetMm = true;
                stlOpt.TargetMaxSizeMm = 80.0;
                ConversionResult resStl = ConversionService.ConvertFile(res3mf.OutputPath, tempDir, OutputFormat.Stl, stlOpt);
                Assert(resStl.Success, "3MF -> STL falhou: " + resStl.ErrorMessage);
                Vec3 szStl = resStl.Scene.Stats.Size;
                double maxStl = Math.Max(szStl.X, Math.Max(szStl.Y, szStl.Z));
                Assert(Math.Abs(maxStl - 80.0) < 1e-2, "AutoResize para 80mm falhou: " + maxStl);

                ConversionResult stlBack = ConversionService.ConvertFile(resStl.OutputPath, Path.Combine(tempDir, "from_stl"), OutputFormat.ThreeMf, new ConversionOptions());
                Assert(stlBack.Success && stlBack.Scene.Stats.IsWatertight, "STL Binario -> 3MF deveria ser estanque!");
                Console.WriteLine("[OK] 3MF -> STL Binario (Auto-resize 80mm) -> 3MF estanque.");

                // 3. Test OBJ (+ MTL color) -> 3MF
                string objPath = Path.Combine(tempDir, "box.obj");
                string mtlPath = Path.Combine(tempDir, "box.mtl");
                File.WriteAllText(mtlPath, "newmtl BluePLA\nKd 0.1 0.4 0.9\n");
                File.WriteAllText(objPath,
                    "mtllib box.mtl\n" +
                    "o Box\nusemtl BluePLA\n" +
                    "v 0 0 0\nv 20 0 0\nv 20 20 0\nv 0 20 0\n" +
                    "v 0 0 20\nv 20 0 20\nv 20 20 20\nv 0 20 20\n" +
                    "f 1 4 3 2\nf 5 6 7 8\nf 1 2 6 5\nf 2 3 7 6\nf 3 4 8 7\nf 4 1 5 8\n");
                ConversionResult resObj = ConversionService.ConvertFile(objPath, tempDir, OutputFormat.ThreeMf, new ConversionOptions());
                Assert(resObj.Success && resObj.Scene.Stats.IsWatertight, "OBJ -> 3MF falhou ou nao estanque!");
                Assert(Math.Abs(resObj.Scene.Stats.VolumeCm3 - 8.0) < 1e-2, "Cubo 20mm deveria ter 8.0 cm3!");
                Assert(resObj.Scene.Materials.Count == 1, "Material MTL nao carregado.");
                Console.WriteLine("[OK] OBJ + MTL (quads triangulados) -> 3MF (Estanque, 8.0 cm3).");

                // 4. Test ASCII PLY -> Binary STL
                string plyPath = Path.Combine(tempDir, "tetra.ply");
                File.WriteAllText(plyPath,
                    "ply\nformat ascii 1.0\nelement vertex 4\nproperty float x\nproperty float y\nproperty float z\n" +
                    "element face 4\nproperty list uchar int vertex_indices\nend_header\n" +
                    "0 0 0\n10 0 0\n0 10 0\n0 0 10\n" +
                    "3 0 2 1\n3 0 1 3\n3 1 2 3\n3 2 0 3\n");
                ConversionResult resPly = ConversionService.ConvertFile(plyPath, tempDir, OutputFormat.Stl, new ConversionOptions());
                Assert(resPly.Success && resPly.Scene.Stats.IsWatertight, "PLY -> STL falhou ou nao estanque!");
                Console.WriteLine("[OK] PLY -> STL Binario (Estanque).");

                // 5. Verify 3MF OPC XML & Windows Explorer thumbnail (Metadata/thumbnail.png + _rels/.rels)
                using (ZipArchive zip = ZipFile.OpenRead(res3mf.OutputPath))
                {
                    Assert(zip.GetEntry("[Content_Types].xml") != null, "Falta [Content_Types].xml");
                    Assert(zip.GetEntry("3D/3dmodel.model") != null, "Falta 3D/3dmodel.model");
                    Assert(zip.GetEntry("3D/Textures/tex_1.png") != null, "Falta textura PNG");

                    ZipArchiveEntry thumbEntry = zip.GetEntry("Metadata/thumbnail.png");
                    Assert(thumbEntry != null, "Falta Metadata/thumbnail.png para previa no Windows Explorer!");
                    using (Stream ts = thumbEntry.Open())
                    {
                        byte[] hdr = new byte[8];
                        ts.Read(hdr, 0, 8);
                        Assert(hdr[0] == 0x89 && hdr[1] == 0x50 && hdr[2] == 0x4E && hdr[3] == 0x47, "Thumbnail nao e PNG valido!");
                    }

                    using (Stream rs = zip.GetEntry("_rels/.rels").Open())
                    using (StreamReader sr = new StreamReader(rs, Encoding.UTF8))
                    {
                        string relsXml = sr.ReadToEnd();
                        Assert(relsXml.Contains("/Metadata/thumbnail.png"), "Falta relacionamento do thumbnail em _rels/.rels!");
                        Assert(relsXml.Contains("relationships/metadata/thumbnail"), "Falta tipo OPC metadata/thumbnail em _rels/.rels!");
                    }
                }
                Console.WriteLine("[OK] Pacote 3MF OPC/XML + Metadata/thumbnail.png (previa no Explorer) verificados.");

                Console.WriteLine("=== TODOS OS TESTES PASSARAM COM SUCESSO! ===");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FALHA: " + ex.ToString());
                return 1;
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception("ASSERT FAILED: " + msg);
        }

        private static void WriteSampleTga(string path, int w, int h)
        {
            byte[] data = new byte[18 + w * h * 3];
            data[2] = 2;
            data[12] = (byte)(w & 0xFF); data[13] = (byte)(w >> 8);
            data[14] = (byte)(h & 0xFF); data[15] = (byte)(h >> 8);
            data[16] = 24;
            for (int i = 0; i < w * h; i++)
            {
                data[18 + i * 3] = 50; data[18 + i * 3 + 1] = 140; data[18 + i * 3 + 2] = 220;
            }
            File.WriteAllBytes(path, data);
        }

        private static void WriteComplexTest3Ds(string path, string texFileName)
        {
            using (MemoryStream editor = new MemoryStream())
            {
                Write(editor, Wrap(0xAFFF, Concat(
                    Wrap(0xA000, CStr("RedMat")),
                    Wrap(0xA020, Wrap(0x0011, new byte[] { 220, 45, 55 }))
                )));
                Write(editor, Wrap(0xAFFF, Concat(
                    Wrap(0xA000, CStr("TexMat")),
                    Wrap(0xA020, Wrap(0x0011, new byte[] { 255, 255, 255 })),
                    Wrap(0xA200, Wrap(0xA300, CStr(texFileName)))
                )));

                float[,] cubeVerts = new float[,]
                {
                    {0,0,5}, {10,0,5}, {10,10,5}, {0,10,5},
                    {0,0,15}, {10,0,15}, {10,10,15}, {0,10,15},
                    {0,0,5}, {10,0,5}
                };
                float[,] cubeUvs = new float[,]
                {
                    {0,0}, {1,0}, {1,1}, {0,1},
                    {0,0}, {1,0}, {1,1}, {0,1},
                    {0,0}, {1,0}
                };
                ushort[,] cubeFaces = new ushort[,]
                {
                    {0,1,2}, {0,2,3},
                    {4,6,5}, {4,7,6},
                    {8,5,9}, {8,4,5},
                    {2,7,3}, {2,6,7},
                    {1,6,2}, {1,5,6},
                    {0,3,7}, {0,7,4},
                    {0,1,1}
                };
                Write(editor, BuildObjChunk("TestCube", cubeVerts, cubeUvs, cubeFaces, "TexMat"));

                float[,] pyrVerts = new float[,]
                {
                    {20,0,5}, {30,0,5}, {30,10,5}, {20,10,5}, {25,5,20}
                };
                ushort[,] pyrFaces = new ushort[,]
                {
                    {0,2,1}, {0,3,2},
                    {0,1,4}, {1,2,4}, {2,3,4}, {3,0,4}
                };
                Write(editor, BuildObjChunk("TestPyramid", pyrVerts, null, pyrFaces, "RedMat"));

                File.WriteAllBytes(path, Wrap(0x4D4D, Wrap(0x3D3D, editor.ToArray())));
            }
        }

        private static byte[] BuildObjChunk(string name, float[,] verts, float[,] uvs, ushort[,] faces, string matName)
        {
            using (MemoryStream mesh = new MemoryStream())
            {
                using (MemoryStream vms = new MemoryStream())
                using (BinaryWriter bw = new BinaryWriter(vms))
                {
                    int n = verts.GetLength(0);
                    bw.Write((ushort)n);
                    for (int i = 0; i < n; i++) { bw.Write(verts[i, 0]); bw.Write(verts[i, 1]); bw.Write(verts[i, 2]); }
                    Write(mesh, Wrap(0x4110, vms.ToArray()));
                }
                if (uvs != null)
                {
                    using (MemoryStream uvms = new MemoryStream())
                    using (BinaryWriter bw = new BinaryWriter(uvms))
                    {
                        int n = uvs.GetLength(0);
                        bw.Write((ushort)n);
                        for (int i = 0; i < n; i++) { bw.Write(uvs[i, 0]); bw.Write(uvs[i, 1]); }
                        Write(mesh, Wrap(0x4140, uvms.ToArray()));
                    }
                }
                using (MemoryStream fms = new MemoryStream())
                using (BinaryWriter bw = new BinaryWriter(fms))
                {
                    int fn = faces.GetLength(0);
                    bw.Write((ushort)fn);
                    for (int i = 0; i < fn; i++) { bw.Write(faces[i, 0]); bw.Write(faces[i, 1]); bw.Write(faces[i, 2]); bw.Write((ushort)7); }
                    using (MemoryStream mms = new MemoryStream())
                    using (BinaryWriter mbw = new BinaryWriter(mms))
                    {
                        mbw.Write(CStr(matName)); mbw.Write((ushort)fn);
                        for (int i = 0; i < fn; i++) mbw.Write((ushort)i);
                        bw.Write(Wrap(0x4130, mms.ToArray()));
                    }
                    Write(mesh, Wrap(0x4120, fms.ToArray()));
                }
                return Wrap(0x4000, Concat(CStr(name), Wrap(0x4100, mesh.ToArray())));
            }
        }

        private static byte[] Wrap(ushort id, byte[] payload)
        {
            byte[] buf = new byte[6 + payload.Length];
            BitConverter.GetBytes(id).CopyTo(buf, 0);
            BitConverter.GetBytes((uint)buf.Length).CopyTo(buf, 2);
            Buffer.BlockCopy(payload, 0, buf, 6, payload.Length);
            return buf;
        }
        private static byte[] CStr(string s)
        {
            byte[] b = Encoding.ASCII.GetBytes(s);
            byte[] r = new byte[b.Length + 1];
            Buffer.BlockCopy(b, 0, r, 0, b.Length);
            return r;
        }
        private static byte[] Concat(params byte[][] parts)
        {
            int total = 0;
            for (int i = 0; i < parts.Length; i++) total += parts[i].Length;
            byte[] res = new byte[total];
            int pos = 0;
            for (int i = 0; i < parts.Length; i++) { Buffer.BlockCopy(parts[i], 0, res, pos, parts[i].Length); pos += parts[i].Length; }
            return res;
        }
        private static void Write(Stream s, byte[] b) { s.Write(b, 0, b.Length); }
    }
}
