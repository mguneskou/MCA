using System;
using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class RunPythonTool : IAssistantTool
    {
        public string Name => "python.run";
        public string Description => "Execute Python code or a Python script inside the active workspace.";
        public string Usage => "{\"tool\":\"python.run\",\"arguments\":{\"code\":\"print(1)\",\"scriptPath\":\"tools/run.py\",\"args\":\"\",\"cwd\":\".\"}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            if (!context.HasWorkspace)
            {
                return ToolResponse.Fail("No workspace loaded.");
            }

            var code = arguments.GetString("code");
            var scriptPath = arguments.GetString("scriptPath");
            var args = arguments.GetString("args");
            var cwd = arguments.GetString("cwd", ".");
            var workingDirectory = context.ResolvePath(cwd);
            if (!context.IsInsideWorkspace(workingDirectory) || !Directory.Exists(workingDirectory))
            {
                return ToolResponse.Fail($"Working directory not found: {cwd}");
            }

            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(scriptPath))
            {
                return ToolResponse.Fail("Either code or scriptPath is required.");
            }

            if (!string.IsNullOrWhiteSpace(scriptPath))
            {
                var fullScriptPath = context.ResolvePath(scriptPath);
                if (!context.IsInsideWorkspace(fullScriptPath) || !File.Exists(fullScriptPath))
                {
                    return ToolResponse.Fail($"Script not found: {scriptPath}");
                }

                var ok = ProcessRunner.RunProcess("python", $"\"{fullScriptPath}\" {args}", workingDirectory, out var stdout, out var stderr);
                return ok ? ToolResponse.Ok(stdout) : ToolResponse.Fail(string.IsNullOrWhiteSpace(stderr) ? stdout : stdout + "\n" + stderr);
            }

            var tempScript = Path.Combine(workingDirectory, $".mca_python_{Guid.NewGuid():N}.py");
            try
            {
                File.WriteAllText(tempScript, code ?? string.Empty);
                var ok = ProcessRunner.RunProcess("python", $"\"{tempScript}\" {args}", workingDirectory, out var stdout, out var stderr);
                return ok ? ToolResponse.Ok(stdout) : ToolResponse.Fail(string.IsNullOrWhiteSpace(stderr) ? stdout : stdout + "\n" + stderr);
            }
            finally
            {
                try { if (File.Exists(tempScript)) File.Delete(tempScript); } catch { }
            }
        }
    }
}