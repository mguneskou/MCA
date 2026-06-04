using System;
using System.Diagnostics;
using System.Text;

namespace MCA.Assistant
{
    public static class ProcessRunner
    {
        public static bool RunProcess(string fileName, string arguments, string workingDirectory, out string stdout, out string stderr)
        {
            stdout = string.Empty;
            stderr = string.Empty;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var p = Process.Start(psi)!;
                var outSb = new StringBuilder();
                var errSb = new StringBuilder();
                p.OutputDataReceived += (s, e) => { if (e.Data != null) outSb.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) errSb.AppendLine(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                stdout = outSb.ToString();
                stderr = errSb.ToString();
                return p.ExitCode == 0;
            }
            catch (Exception ex)
            {
                stderr = ex.Message;
                return false;
            }
        }

        public static bool RunDotnetCommand(string args, string workingDirectory, out string stdout, out string stderr)
        {
            return RunProcess("dotnet", args, workingDirectory, out stdout, out stderr);
        }
    }
}
