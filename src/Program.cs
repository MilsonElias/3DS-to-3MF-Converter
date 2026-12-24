using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using ThreeDsToThreeMf.Models;
using ThreeDsToThreeMf.Services;
using ThreeDsToThreeMf.UI;

namespace ThreeDsToThreeMf
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && HasArg(args, "--cli"))
            {
                RunCli(args);
                return;
            }

            Application app = new Application();
            MainWindow win = new MainWindow();

            if (args != null && args.Length > 0)
            {
                List<string> initialFiles = new List<string>();
                for (int i = 0; i < args.Length; i++)
                {
                    if (File.Exists(args[i]))
                        initialFiles.Add(args[i]);
                }
                if (initialFiles.Count > 0)
                {
                    win.Loaded += delegate { win.EnqueueFiles(initialFiles.ToArray()); };
                }
            }

            app.Run(win);
        }

        private static bool HasArg(string[] args, string flag)
        {
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static void RunCli(string[] args)
        {
            ConversionOptions opts = new ConversionOptions();
            OutputFormat fmt = OutputFormat.ThreeMf;
            string outDir = null;
            List<string> inputs = new List<string>();

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a.Equals("--cli", StringComparison.OrdinalIgnoreCase)) continue;
                if (a.Equals("--out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    outDir = args[++i];
                else if (a.Equals("--stl", StringComparison.OrdinalIgnoreCase))
                    fmt = OutputFormat.Stl;
                else if (a.Equals("--obj", StringComparison.OrdinalIgnoreCase))
                    fmt = OutputFormat.Obj;
                else if (a.Equals("--3mf", StringComparison.OrdinalIgnoreCase))
                    fmt = OutputFormat.ThreeMf;
                else if (a.Equals("--size", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    double mm;
                    if (double.TryParse(args[++i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out mm) && mm > 0.1)
                    {
                        opts.AutoResizeToTargetMm = true;
                        opts.TargetMaxSizeMm = mm;
                    }
                }
                else if (File.Exists(a))
                    inputs.Add(a);
            }

            for (int i = 0; i < inputs.Count; i++)
            {
                ConversionResult res = ConversionService.ConvertFile(inputs[i], outDir, fmt, opts);
                if (!res.Success)
                    Environment.ExitCode = 1;
            }
        }
    }
}
