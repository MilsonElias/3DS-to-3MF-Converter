using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using ThreeDsToThreeMf.Formats;
using ThreeDsToThreeMf.Models;
using ThreeDsToThreeMf.Processing;

namespace ThreeDsToThreeMf.Services
{
    public class ConversionResult
    {
        public bool Success;
        public string InputPath;
        public string OutputPath;
        public string InputFormatLabel;
        public string OutputFormatLabel;
        public long InputSizeBytes;
        public long OutputSizeBytes;
        public TimeSpan Elapsed;
        public Scene3D Scene;
        public byte[] ThumbnailPngBytes;
        public string ErrorMessage;
    }

    public static class ConversionService
    {
        public static readonly string[] SupportedInputExtensions = new string[]
        {
            ".3ds", ".obj", ".stl", ".ply", ".3mf"
        };

        public static bool IsSupportedInput(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            for (int i = 0; i < SupportedInputExtensions.Length; i++)
                if (SupportedInputExtensions[i] == ext) return true;
            return false;
        }

        public static string GetExtensionForOutput(OutputFormat format)
        {
            switch (format)
            {
                case OutputFormat.Stl: return ".stl";
                case OutputFormat.Obj: return ".obj";
                case OutputFormat.ThreeDs: return ".3ds";
                default: return ".3mf";
            }
        }

        public static ConversionResult ConvertFile(
            string inputPath,
            string outputDirectory,
            OutputFormat outputFormat,
            ConversionOptions options)
        {
            return ConvertFile(inputPath, outputDirectory, null, outputFormat, options);
        }

        public static ConversionResult ConvertFile(
            string inputPath,
            string outputDirectory,
            string explicitOutputFilePath,
            OutputFormat outputFormat,
            ConversionOptions options)
        {
            Stopwatch sw = Stopwatch.StartNew();
            ConversionResult result = new ConversionResult();
            result.InputPath = inputPath;
            result.InputFormatLabel = Path.GetExtension(inputPath ?? "").TrimStart('.').ToUpperInvariant();
            result.OutputFormatLabel = GetExtensionForOutput(outputFormat).TrimStart('.').ToUpperInvariant();

            try
            {
                if (!File.Exists(inputPath))
                    throw new FileNotFoundException("Arquivo de entrada não encontrado.", inputPath);

                FileInfo inInfo = new FileInfo(inputPath);
                result.InputSizeBytes = inInfo.Length;

                string outputPath;
                if (!string.IsNullOrEmpty(explicitOutputFilePath))
                {
                    outputPath = explicitOutputFilePath;
                    string explicitDir = Path.GetDirectoryName(outputPath);
                    if (!string.IsNullOrEmpty(explicitDir) && !Directory.Exists(explicitDir))
                        Directory.CreateDirectory(explicitDir);
                }
                else
                {
                    string targetDir = string.IsNullOrEmpty(outputDirectory)
                        ? Path.GetDirectoryName(inputPath)
                        : outputDirectory;
                    if (string.IsNullOrEmpty(targetDir))
                        targetDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

                    if (!Directory.Exists(targetDir))
                        Directory.CreateDirectory(targetDir);

                    string baseName = Path.GetFileNameWithoutExtension(inputPath);
                    string outExt = GetExtensionForOutput(outputFormat);
                    outputPath = Path.Combine(targetDir, baseName + outExt);

                    // Avoid overwriting the input file if re-optimizing in the same format & folder
                    if (string.Equals(outputPath, inputPath, StringComparison.OrdinalIgnoreCase))
                        outputPath = Path.Combine(targetDir, baseName + "_print" + outExt);
                }

                Scene3D scene = ReadAnySupportedFormat(inputPath);
                MeshProcessor.Process(scene, options);

                // Render crisp 256x256 3D isometric thumbnail (for Windows Explorer .3mf preview & in-app preview)
                byte[] thumbBytes = null;
                try { thumbBytes = ThumbnailRenderer.RenderPng(scene, 256); } catch { }
                result.ThumbnailPngBytes = thumbBytes;

                WriteOutputFormat(scene, outputPath, outputFormat, options, thumbBytes);

                FileInfo outInfo = new FileInfo(outputPath);
                result.OutputPath = outputPath;
                result.OutputSizeBytes = outInfo.Exists ? outInfo.Length : 0;
                result.Scene = scene;
                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }
            finally
            {
                sw.Stop();
                result.Elapsed = sw.Elapsed;
            }

            return result;
        }

        private static Scene3D ReadAnySupportedFormat(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            switch (ext)
            {
                case ".3ds": return ThreeDsReader.Read(filePath);
                case ".3mf": return ThreeMfReader.Read(filePath);
                case ".stl": return StlFormat.Read(filePath);
                case ".obj": return ObjFormat.Read(filePath);
                case ".ply": return PlyReader.Read(filePath);
                default:
                    throw new NotSupportedException("Formato não suportado: " + ext + " (aceitos: 3DS, OBJ, STL, PLY, 3MF).");
            }
        }

        private static void WriteOutputFormat(Scene3D scene, string outputPath, OutputFormat format, ConversionOptions options, byte[] thumbBytes)
        {
            switch (format)
            {
                case OutputFormat.ThreeMf:
                    ThreeMfWriter.Write(scene, outputPath, options, thumbBytes);
                    break;
                case OutputFormat.Stl:
                    StlFormat.WriteBinary(scene, outputPath);
                    break;
                case OutputFormat.Obj:
                    ObjFormat.Write(scene, outputPath);
                    break;
                case OutputFormat.ThreeDs:
                    ThreeDsWriter.Write(scene, outputPath);
                    break;
            }
        }

        public static string DownloadUrlToTempFile(string url)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

            Uri uri = new Uri(url.Trim());
            string fileName = Path.GetFileName(uri.LocalPath);
            if (string.IsNullOrEmpty(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                fileName = "model_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".3ds";

            if (!IsSupportedInput(fileName))
                fileName = Path.GetFileNameWithoutExtension(fileName) + ".3ds";

            string tempDir = Path.Combine(Path.GetTempPath(), "3DForge_Downloads");
            if (!Directory.Exists(tempDir))
                Directory.CreateDirectory(tempDir);

            string localPath = Path.Combine(tempDir, fileName);
            int counter = 1;
            while (File.Exists(localPath))
            {
                localPath = Path.Combine(tempDir,
                    Path.GetFileNameWithoutExtension(fileName) + "_" + counter + Path.GetExtension(fileName));
                counter++;
            }

            using (WebClient wc = new WebClient())
            {
                wc.Headers.Add("User-Agent", "3DForge-PrintConverter/2.0");
                wc.DownloadFile(uri, localPath);
            }

            return localPath;
        }

        public static void CreateBatchZip(List<string> filePaths, string zipOutputPath)
        {
            if (File.Exists(zipOutputPath))
                File.Delete(zipOutputPath);

            HashSet<string> usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using (FileStream fs = new FileStream(zipOutputPath, FileMode.Create, FileAccess.Write))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                for (int i = 0; i < filePaths.Count; i++)
                {
                    string path = filePaths[i];
                    if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;

                    string entryName = Path.GetFileName(path);
                    int dup = 1;
                    while (usedNames.Contains(entryName))
                    {
                        entryName = Path.GetFileNameWithoutExtension(path) + "_" + dup + Path.GetExtension(path);
                        dup++;
                    }
                    usedNames.Add(entryName);

                    zip.CreateEntryFromFile(path, entryName, CompressionLevel.Optimal);
                }
            }
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024.0) return kb.ToString("0.0") + " KB";
            double mb = kb / 1024.0;
            if (mb < 1024.0) return mb.ToString("0.00") + " MB";
            return (mb / 1024.0).ToString("0.00") + " GB";
        }
    }
}
