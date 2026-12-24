using System;
using System.Collections.Generic;

namespace ThreeDsToThreeMf.Models
{
    public struct Vec3
    {
        public double X;
        public double Y;
        public double Z;

        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator *(Vec3 a, double s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X
            );
        }

        public static double Dot(Vec3 a, Vec3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public double LengthSquared()
        {
            return X * X + Y * Y + Z * Z;
        }

        public double Length()
        {
            return Math.Sqrt(LengthSquared());
        }

        public Vec3 Normalized()
        {
            double len = Length();
            if (len < 1e-12) return new Vec3(0, 0, 1);
            return new Vec3(X / len, Y / len, Z / len);
        }

        public bool IsValid()
        {
            return !double.IsNaN(X) && !double.IsInfinity(X) &&
                   !double.IsNaN(Y) && !double.IsInfinity(Y) &&
                   !double.IsNaN(Z) && !double.IsInfinity(Z);
        }
    }

    public struct Vec2
    {
        public double U;
        public double V;

        public Vec2(double u, double v)
        {
            U = u;
            V = v;
        }
    }

    public struct ColorRgba
    {
        public byte R;
        public byte G;
        public byte B;
        public byte A;

        public ColorRgba(byte r, byte g, byte b, byte a)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public string To3MfHex()
        {
            if (A == 255)
                return string.Format("#{0:X2}{1:X2}{2:X2}", R, G, B);
            return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", R, G, B, A);
        }

        public static ColorRgba DefaultGray
        {
            get { return new ColorRgba(195, 205, 218, 255); }
        }
    }

    public class MaterialInfo
    {
        public string Name;
        public ColorRgba DiffuseColor;
        public float Opacity;
        public string TextureFileName;
        public byte[] TexturePngOrJpgBytes;
        public string TextureContentType;
        public string TextureExtension;
        public float UScale;
        public float VScale;
        public float UOffset;
        public float VOffset;

        public MaterialInfo()
        {
            Name = "Default";
            DiffuseColor = ColorRgba.DefaultGray;
            Opacity = 1.0f;
            UScale = 1.0f;
            VScale = 1.0f;
            UOffset = 0.0f;
            VOffset = 0.0f;
        }
    }

    public struct Triangle
    {
        public int V0;
        public int V1;
        public int V2;
        public int MaterialIndex;

        public Triangle(int v0, int v1, int v2, int materialIndex)
        {
            V0 = v0;
            V1 = v1;
            V2 = v2;
            MaterialIndex = materialIndex;
        }
    }

    public class MeshObject
    {
        public string Name;
        public List<Vec3> Vertices;
        public List<Vec2> UVs;
        public List<Triangle> Triangles;
        public double[] LocalMatrix;

        public MeshObject()
        {
            Name = "Object";
            Vertices = new List<Vec3>();
            UVs = new List<Vec2>();
            Triangles = new List<Triangle>();
        }
    }

    public class ProcessingStats
    {
        public int OriginalObjects;
        public int OriginalVertices;
        public int OriginalTriangles;
        public int FinalObjects;
        public int FinalVertices;
        public int FinalTriangles;
        public int WeldedVertices;
        public int DegenerateTrianglesRemoved;
        public int FlippedTriangles;
        public int EmbeddedTextures;

        // 3D Printing Diagnostics
        public int OpenBoundaryEdges;
        public int NonManifoldEdges;
        public bool IsWatertight;
        public double VolumeCm3;

        public Vec3 BoundsMin;
        public Vec3 BoundsMax;

        public Vec3 Size
        {
            get { return BoundsMax - BoundsMin; }
        }
    }

    public class Scene3D
    {
        public string SourcePath;
        public float MasterScale;
        public List<MeshObject> Objects;
        public List<MaterialInfo> Materials;
        public List<string> Warnings;
        public ProcessingStats Stats;

        public Scene3D()
        {
            MasterScale = 1.0f;
            Objects = new List<MeshObject>();
            Materials = new List<MaterialInfo>();
            Warnings = new List<string>();
            Stats = new ProcessingStats();
        }
    }

    public enum AxisMode
    {
        KeepOriginal = 0,
        YUpToZUp = 1,
        ZUpToYUp = 2
    }

    public enum OutputFormat
    {
        ThreeMf = 0,
        Stl = 1,
        Obj = 2,
        ThreeDs = 3
    }

    public class ConversionOptions
    {
        public string Unit;
        public double ScaleFactor;
        public bool AutoResizeToTargetMm;
        public double TargetMaxSizeMm;
        public AxisMode AxisMode;
        public bool WeldDuplicateVertices;
        public double WeldTolerance;
        public bool RemoveDegenerateFaces;
        public bool FixWindingAndNormals;
        public bool IncludeMaterialsAndColors;
        public bool IncludeTextures;
        public bool MergeObjects;
        public bool CenterOnPrintBed;
        public bool ApplyMasterScale;

        public ConversionOptions()
        {
            Unit = "millimeter";
            ScaleFactor = 1.0;
            AutoResizeToTargetMm = false;
            TargetMaxSizeMm = 100.0;
            AxisMode = AxisMode.KeepOriginal;
            WeldDuplicateVertices = true;
            WeldTolerance = 1e-5;
            RemoveDegenerateFaces = true;
            FixWindingAndNormals = true;
            IncludeMaterialsAndColors = true;
            IncludeTextures = true;
            MergeObjects = false;
            CenterOnPrintBed = true; // Default ON for 3D printing!
            ApplyMasterScale = false;
        }

        public ConversionOptions Clone()
        {
            return (ConversionOptions)this.MemberwiseClone();
        }
    }
}
