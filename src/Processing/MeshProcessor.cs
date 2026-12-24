using System;
using System.Collections.Generic;
using ThreeDsToThreeMf.Formats;
using ThreeDsToThreeMf.Models;

namespace ThreeDsToThreeMf.Processing
{
    /// <summary>
    /// Mesh processing & 3D-printing preparation pipeline:
    /// - Scales, transforms axes, and optionally auto-resizes to target mm dimension
    /// - Welds duplicate vertices using spatial hashing
    /// - Removes degenerate/invalid faces
    /// - Repairs triangle winding & ensures outward normals via signed volume
    /// - Aligns model flat on print bed (X/Y centered, min Z = 0)
    /// - Evaluates 3D-printability (watertightness, open edges, non-manifold edges, volume cm³)
    /// </summary>
    public static class MeshProcessor
    {
        public static void Process(Scene3D scene, ConversionOptions options)
        {
            if (scene == null) throw new ArgumentNullException("scene");
            if (options == null) options = new ConversionOptions();

            ProcessingStats stats = new ProcessingStats();
            stats.OriginalObjects = scene.Objects.Count;
            for (int i = 0; i < scene.Objects.Count; i++)
            {
                stats.OriginalVertices += scene.Objects[i].Vertices.Count;
                stats.OriginalTriangles += scene.Objects[i].Triangles.Count;
            }

            // 1. Load textures (if enabled)
            if (options.IncludeTextures && scene.Materials != null)
            {
                for (int i = 0; i < scene.Materials.Count; i++)
                {
                    MaterialInfo m = scene.Materials[i];
                    if (string.IsNullOrEmpty(m.TextureFileName)) continue;
                    if (m.TexturePngOrJpgBytes != null && m.TexturePngOrJpgBytes.Length > 0)
                    {
                        stats.EmbeddedTextures++;
                        continue;
                    }

                    byte[] bytes;
                    string ctype;
                    string ext;
                    if (TextureLoader.TryLoadTextureFor3Mf(scene.SourcePath, m.TextureFileName, out bytes, out ctype, out ext))
                    {
                        m.TexturePngOrJpgBytes = bytes;
                        m.TextureContentType = ctype;
                        m.TextureExtension = ext;
                        stats.EmbeddedTextures++;
                    }
                    else
                    {
                        scene.Warnings.Add("Textura não encontrada ao lado do arquivo: " + m.TextureFileName);
                    }
                }
            }

            // 2. Compute scale factor
            double scale = options.ScaleFactor;
            if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0) scale = 1.0;
            if (options.ApplyMasterScale && scene.MasterScale > 0f && Math.Abs(scene.MasterScale - 1.0f) > 1e-6f)
                scale *= scene.MasterScale;

            // 3. Process each object
            List<MeshObject> cleanedObjects = new List<MeshObject>();
            for (int i = 0; i < scene.Objects.Count; i++)
            {
                MeshObject obj = scene.Objects[i];
                TransformVertices(obj, scale, options.AxisMode);

                if (options.WeldDuplicateVertices)
                    stats.WeldedVertices += WeldVertices(obj, options.WeldTolerance, options.IncludeTextures);

                if (options.RemoveDegenerateFaces)
                    stats.DegenerateTrianglesRemoved += RemoveDegenerateTriangles(obj);

                if (options.FixWindingAndNormals)
                    stats.FlippedTriangles += RepairWinding(obj);

                CompactUnusedVertices(obj);

                if (obj.Vertices.Count > 0 && obj.Triangles.Count > 0)
                    cleanedObjects.Add(obj);
            }

            // 4. Optional Merge Objects
            if (options.MergeObjects && cleanedObjects.Count > 1)
            {
                MeshObject merged = MergeAllObjects(cleanedObjects);
                cleanedObjects.Clear();
                cleanedObjects.Add(merged);
            }

            scene.Objects = cleanedObjects;

            // 5. Optional Auto-Resize so largest side equals TargetMaxSizeMm
            ComputeBounds(scene, out stats.BoundsMin, out stats.BoundsMax);
            if (options.AutoResizeToTargetMm && options.TargetMaxSizeMm > 0.1 && scene.Objects.Count > 0)
            {
                Vec3 sz = stats.BoundsMax - stats.BoundsMin;
                double maxDim = Math.Max(sz.X, Math.Max(sz.Y, sz.Z));
                if (maxDim > 1e-9)
                {
                    double factor = options.TargetMaxSizeMm / maxDim;
                    for (int i = 0; i < scene.Objects.Count; i++)
                    {
                        List<Vec3> verts = scene.Objects[i].Vertices;
                        for (int v = 0; v < verts.Count; v++)
                            verts[v] = verts[v] * factor;
                    }
                    ComputeBounds(scene, out stats.BoundsMin, out stats.BoundsMax);
                }
            }

            // 6. Optional Center on Print Bed (X/Y centered at 0, base flat at Z=0)
            if (options.CenterOnPrintBed && scene.Objects.Count > 0)
            {
                double cx = (stats.BoundsMin.X + stats.BoundsMax.X) * 0.5;
                double cy = (stats.BoundsMin.Y + stats.BoundsMax.Y) * 0.5;
                double minZ = stats.BoundsMin.Z;
                Vec3 shift = new Vec3(-cx, -cy, -minZ);

                for (int i = 0; i < scene.Objects.Count; i++)
                {
                    List<Vec3> verts = scene.Objects[i].Vertices;
                    for (int v = 0; v < verts.Count; v++)
                        verts[v] = verts[v] + shift;
                }

                ComputeBounds(scene, out stats.BoundsMin, out stats.BoundsMax);
            }

            // 7. Final stats & 3D Printing Diagnostics (watertightness & volume)
            stats.FinalObjects = scene.Objects.Count;
            double totalSignedVolMm3 = 0.0;
            int totalOpenEdges = 0;
            int totalNonManifold = 0;

            for (int i = 0; i < scene.Objects.Count; i++)
            {
                MeshObject obj = scene.Objects[i];
                stats.FinalVertices += obj.Vertices.Count;
                stats.FinalTriangles += obj.Triangles.Count;

                int openE, nonManE;
                double volMm3;
                AnalyzePrintability(obj, out openE, out nonManE, out volMm3);
                totalOpenEdges += openE;
                totalNonManifold += nonManE;
                totalSignedVolMm3 += volMm3;
            }

            stats.OpenBoundaryEdges = totalOpenEdges;
            stats.NonManifoldEdges = totalNonManifold;
            stats.IsWatertight = (stats.FinalTriangles > 0 && totalOpenEdges == 0 && totalNonManifold == 0);
            stats.VolumeCm3 = Math.Abs(totalSignedVolMm3) / 1000.0;

            scene.Stats = stats;
        }

        private static void AnalyzePrintability(MeshObject obj, out int openEdges, out int nonManifoldEdges, out double volumeMm3)
        {
            openEdges = 0;
            nonManifoldEdges = 0;
            volumeMm3 = 0.0;

            if (obj.Triangles.Count == 0) return;

            // Spatial weld purely for topological edge analysis (so UV seam splits don't look like holes!)
            Dictionary<SpatialKey, int> posMap = new Dictionary<SpatialKey, int>(obj.Vertices.Count);
            int[] posIdx = new int[obj.Vertices.Count];
            for (int i = 0; i < obj.Vertices.Count; i++)
            {
                Vec3 p = obj.Vertices[i];
                SpatialKey k = new SpatialKey(
                    (long)Math.Round(p.X * 1e4),
                    (long)Math.Round(p.Y * 1e4),
                    (long)Math.Round(p.Z * 1e4), 0, 0);
                int id;
                if (!posMap.TryGetValue(k, out id))
                {
                    id = posMap.Count;
                    posMap[k] = id;
                }
                posIdx[i] = id;
            }

            Dictionary<long, int> edgeCounts = new Dictionary<long, int>(obj.Triangles.Count * 2);
            double vol6 = 0.0;

            for (int i = 0; i < obj.Triangles.Count; i++)
            {
                Triangle t = obj.Triangles[i];
                Vec3 a = obj.Vertices[t.V0];
                Vec3 b = obj.Vertices[t.V1];
                Vec3 c = obj.Vertices[t.V2];
                vol6 += Vec3.Dot(a, Vec3.Cross(b, c));

                int p0 = posIdx[t.V0];
                int p1 = posIdx[t.V1];
                int p2 = posIdx[t.V2];
                IncrementEdge(edgeCounts, p0, p1);
                IncrementEdge(edgeCounts, p1, p2);
                IncrementEdge(edgeCounts, p2, p0);
            }

            foreach (KeyValuePair<long, int> kv in edgeCounts)
            {
                if (kv.Value == 1) openEdges++;
                else if (kv.Value > 2) nonManifoldEdges++;
            }

            volumeMm3 = vol6 / 6.0;
        }

        private static void IncrementEdge(Dictionary<long, int> map, int a, int b)
        {
            if (a == b) return;
            long key = MakeUndirectedEdgeKey(a, b);
            int cnt;
            if (map.TryGetValue(key, out cnt)) map[key] = cnt + 1;
            else map[key] = 1;
        }

        private static void TransformVertices(MeshObject obj, double scale, AxisMode axisMode)
        {
            for (int i = 0; i < obj.Vertices.Count; i++)
            {
                Vec3 p = obj.Vertices[i];
                if (!p.IsValid()) p = new Vec3(0, 0, 0);

                double x = p.X * scale;
                double y = p.Y * scale;
                double z = p.Z * scale;

                if (axisMode == AxisMode.YUpToZUp)
                {
                    double ny = -z;
                    double nz = y;
                    y = ny;
                    z = nz;
                }
                else if (axisMode == AxisMode.ZUpToYUp)
                {
                    double ny = z;
                    double nz = -y;
                    y = ny;
                    z = nz;
                }

                obj.Vertices[i] = new Vec3(x, y, z);
            }
        }

        private struct SpatialKey : IEquatable<SpatialKey>
        {
            public long X, Y, Z, U, V;

            public SpatialKey(long x, long y, long z, long u, long v)
            {
                X = x; Y = y; Z = z; U = u; V = v;
            }

            public bool Equals(SpatialKey other)
            {
                return X == other.X && Y == other.Y && Z == other.Z && U == other.U && V == other.V;
            }

            public override bool Equals(object obj)
            {
                return obj is SpatialKey && Equals((SpatialKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = 17;
                    h = h * 31 + X.GetHashCode();
                    h = h * 31 + Y.GetHashCode();
                    h = h * 31 + Z.GetHashCode();
                    h = h * 31 + U.GetHashCode();
                    h = h * 31 + V.GetHashCode();
                    return h;
                }
            }
        }

        private static int WeldVertices(MeshObject obj, double tolerance, bool preserveUvs)
        {
            int originalCount = obj.Vertices.Count;
            if (originalCount == 0) return 0;

            double invTol = (tolerance > 1e-12) ? (1.0 / tolerance) : 1e5;
            bool hasUvs = preserveUvs && obj.UVs != null && obj.UVs.Count == originalCount;

            Dictionary<SpatialKey, int> grid = new Dictionary<SpatialKey, int>(originalCount);
            List<Vec3> newVerts = new List<Vec3>(originalCount);
            List<Vec2> newUvs = hasUvs ? new List<Vec2>(originalCount) : null;
            int[] remap = new int[originalCount];

            for (int i = 0; i < originalCount; i++)
            {
                Vec3 p = obj.Vertices[i];
                long qx = (long)Math.Round(p.X * invTol);
                long qy = (long)Math.Round(p.Y * invTol);
                long qz = (long)Math.Round(p.Z * invTol);
                long qu = 0, qv = 0;
                if (hasUvs)
                {
                    Vec2 uv = obj.UVs[i];
                    qu = (long)Math.Round(uv.U * 1e4);
                    qv = (long)Math.Round(uv.V * 1e4);
                }

                SpatialKey key = new SpatialKey(qx, qy, qz, qu, qv);
                int idx;
                if (!grid.TryGetValue(key, out idx))
                {
                    idx = newVerts.Count;
                    grid[key] = idx;
                    newVerts.Add(p);
                    if (hasUvs) newUvs.Add(obj.UVs[i]);
                }
                remap[i] = idx;
            }

            int welded = originalCount - newVerts.Count;
            if (welded > 0)
            {
                obj.Vertices = newVerts;
                if (hasUvs) obj.UVs = newUvs;
                for (int t = 0; t < obj.Triangles.Count; t++)
                {
                    Triangle tri = obj.Triangles[t];
                    if (tri.V0 >= 0 && tri.V0 < originalCount &&
                        tri.V1 >= 0 && tri.V1 < originalCount &&
                        tri.V2 >= 0 && tri.V2 < originalCount)
                    {
                        obj.Triangles[t] = new Triangle(remap[tri.V0], remap[tri.V1], remap[tri.V2], tri.MaterialIndex);
                    }
                }
            }

            return welded;
        }

        private static int RemoveDegenerateTriangles(MeshObject obj)
        {
            int vCount = obj.Vertices.Count;
            List<Triangle> valid = new List<Triangle>(obj.Triangles.Count);
            int removed = 0;

            for (int i = 0; i < obj.Triangles.Count; i++)
            {
                Triangle t = obj.Triangles[i];
                if (t.V0 < 0 || t.V0 >= vCount ||
                    t.V1 < 0 || t.V1 >= vCount ||
                    t.V2 < 0 || t.V2 >= vCount ||
                    t.V0 == t.V1 || t.V1 == t.V2 || t.V2 == t.V0)
                {
                    removed++;
                    continue;
                }

                Vec3 a = obj.Vertices[t.V0];
                Vec3 b = obj.Vertices[t.V1];
                Vec3 c = obj.Vertices[t.V2];
                Vec3 cross = Vec3.Cross(b - a, c - a);
                if (cross.LengthSquared() < 1e-20)
                {
                    removed++;
                    continue;
                }

                valid.Add(t);
            }

            obj.Triangles = valid;
            return removed;
        }

        private static int RepairWinding(MeshObject obj)
        {
            int triCount = obj.Triangles.Count;
            if (triCount == 0) return 0;

            Dictionary<long, List<int>> edgeToTris = new Dictionary<long, List<int>>(triCount * 2);
            for (int i = 0; i < triCount; i++)
            {
                Triangle t = obj.Triangles[i];
                AddEdge(edgeToTris, t.V0, t.V1, i);
                AddEdge(edgeToTris, t.V1, t.V2, i);
                AddEdge(edgeToTris, t.V2, t.V0, i);
            }

            bool[] visited = new bool[triCount];
            int totalFlipped = 0;
            Queue<int> queue = new Queue<int>();

            for (int start = 0; start < triCount; start++)
            {
                if (visited[start]) continue;

                List<int> component = new List<int>();
                visited[start] = true;
                queue.Enqueue(start);

                while (queue.Count > 0)
                {
                    int curIdx = queue.Dequeue();
                    component.Add(curIdx);
                    Triangle cur = obj.Triangles[curIdx];

                    int[] eA = new int[] { cur.V0, cur.V1, cur.V2 };
                    int[] eB = new int[] { cur.V1, cur.V2, cur.V0 };

                    for (int e = 0; e < 3; e++)
                    {
                        int u = eA[e];
                        int v = eB[e];
                        long key = MakeUndirectedEdgeKey(u, v);
                        List<int> adj;
                        if (!edgeToTris.TryGetValue(key, out adj) || adj.Count != 2)
                            continue;

                        int nextIdx = (adj[0] == curIdx) ? adj[1] : adj[0];
                        if (visited[nextIdx]) continue;

                        Triangle next = obj.Triangles[nextIdx];
                        if (HasDirectedEdge(next, u, v))
                        {
                            obj.Triangles[nextIdx] = new Triangle(next.V0, next.V2, next.V1, next.MaterialIndex);
                            totalFlipped++;
                        }

                        visited[nextIdx] = true;
                        queue.Enqueue(nextIdx);
                    }
                }

                bool isClosed = true;
                double signedVol6 = 0.0;
                for (int i = 0; i < component.Count; i++)
                {
                    Triangle t = obj.Triangles[component[i]];
                    Vec3 a = obj.Vertices[t.V0];
                    Vec3 b = obj.Vertices[t.V1];
                    Vec3 c = obj.Vertices[t.V2];
                    signedVol6 += Vec3.Dot(a, Vec3.Cross(b, c));

                    if (isClosed)
                    {
                        if (edgeToTris[MakeUndirectedEdgeKey(t.V0, t.V1)].Count != 2 ||
                            edgeToTris[MakeUndirectedEdgeKey(t.V1, t.V2)].Count != 2 ||
                            edgeToTris[MakeUndirectedEdgeKey(t.V2, t.V0)].Count != 2)
                        {
                            isClosed = false;
                        }
                    }
                }

                if (isClosed && signedVol6 < -1e-9)
                {
                    for (int i = 0; i < component.Count; i++)
                    {
                        int idx = component[i];
                        Triangle t = obj.Triangles[idx];
                        obj.Triangles[idx] = new Triangle(t.V0, t.V2, t.V1, t.MaterialIndex);
                        totalFlipped++;
                    }
                }
            }

            return totalFlipped;
        }

        private static long MakeUndirectedEdgeKey(int a, int b)
        {
            long lo = a < b ? a : b;
            long hi = a < b ? b : a;
            return (lo << 32) | (uint)hi;
        }

        private static void AddEdge(Dictionary<long, List<int>> map, int a, int b, int triIndex)
        {
            long key = MakeUndirectedEdgeKey(a, b);
            List<int> list;
            if (!map.TryGetValue(key, out list))
            {
                list = new List<int>(2);
                map[key] = list;
            }
            list.Add(triIndex);
        }

        private static bool HasDirectedEdge(Triangle t, int u, int v)
        {
            return (t.V0 == u && t.V1 == v) ||
                   (t.V1 == u && t.V2 == v) ||
                   (t.V2 == u && t.V0 == v);
        }

        private static void CompactUnusedVertices(MeshObject obj)
        {
            int vCount = obj.Vertices.Count;
            if (vCount == 0 || obj.Triangles.Count == 0) return;

            bool[] used = new bool[vCount];
            for (int i = 0; i < obj.Triangles.Count; i++)
            {
                Triangle t = obj.Triangles[i];
                used[t.V0] = true;
                used[t.V1] = true;
                used[t.V2] = true;
            }

            int usedCount = 0;
            for (int i = 0; i < vCount; i++)
                if (used[i]) usedCount++;

            if (usedCount == vCount) return;

            bool hasUvs = obj.UVs != null && obj.UVs.Count == vCount;
            List<Vec3> newVerts = new List<Vec3>(usedCount);
            List<Vec2> newUvs = hasUvs ? new List<Vec2>(usedCount) : null;
            int[] remap = new int[vCount];

            for (int i = 0; i < vCount; i++)
            {
                if (used[i])
                {
                    remap[i] = newVerts.Count;
                    newVerts.Add(obj.Vertices[i]);
                    if (hasUvs) newUvs.Add(obj.UVs[i]);
                }
            }

            for (int i = 0; i < obj.Triangles.Count; i++)
            {
                Triangle t = obj.Triangles[i];
                obj.Triangles[i] = new Triangle(remap[t.V0], remap[t.V1], remap[t.V2], t.MaterialIndex);
            }

            obj.Vertices = newVerts;
            if (hasUvs) obj.UVs = newUvs;
        }

        private static MeshObject MergeAllObjects(List<MeshObject> objects)
        {
            MeshObject merged = new MeshObject();
            merged.Name = "MergedModel";
            bool allHaveUvs = true;
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i].UVs == null || objects[i].UVs.Count != objects[i].Vertices.Count)
                {
                    allHaveUvs = false;
                    break;
                }
            }

            for (int i = 0; i < objects.Count; i++)
            {
                MeshObject src = objects[i];
                int offset = merged.Vertices.Count;
                merged.Vertices.AddRange(src.Vertices);
                if (allHaveUvs) merged.UVs.AddRange(src.UVs);
                for (int t = 0; t < src.Triangles.Count; t++)
                {
                    Triangle tri = src.Triangles[t];
                    merged.Triangles.Add(new Triangle(tri.V0 + offset, tri.V1 + offset, tri.V2 + offset, tri.MaterialIndex));
                }
            }

            return merged;
        }

        public static void ComputeBounds(Scene3D scene, out Vec3 min, out Vec3 max)
        {
            bool any = false;
            double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;

            for (int i = 0; i < scene.Objects.Count; i++)
            {
                List<Vec3> verts = scene.Objects[i].Vertices;
                for (int v = 0; v < verts.Count; v++)
                {
                    Vec3 p = verts[v];
                    if (p.X < minX) minX = p.X;
                    if (p.Y < minY) minY = p.Y;
                    if (p.Z < minZ) minZ = p.Z;
                    if (p.X > maxX) maxX = p.X;
                    if (p.Y > maxY) maxY = p.Y;
                    if (p.Z > maxZ) maxZ = p.Z;
                    any = true;
                }
            }

            if (!any)
            {
                min = new Vec3(0, 0, 0);
                max = new Vec3(0, 0, 0);
            }
            else
            {
                min = new Vec3(minX, minY, minZ);
                max = new Vec3(maxX, maxY, maxZ);
            }
        }
    }
}
