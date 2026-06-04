using System;
using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class RunPowerShellTool : IAssistantTool
    {
        public string Name => "powershell.run";
        public string Description => "Execute a PowerShell command inside the active workspace.";
        public string Usage => "{\"tool\":\"powershell.run\",\"arguments\":{\"command\":\"Get-ChildItem\",\"cwd\":\".\"}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            if (!context.HasWorkspace)
            {
                return ToolResponse.Fail("No workspace loaded.");
            }

            var command = arguments.GetString("command");
            var cwd = arguments.GetString("cwd", ".");
            if (string.IsNullOrWhiteSpace(command))
            {
                return ToolResponse.Fail("Command is required.");
            }

            var workingDirectory = context.ResolvePath(cwd);
            if (!context.IsInsideWorkspace(workingDirectory) || !Directory.Exists(workingDirectory))
            {
                return ToolResponse.Fail($"Working directory not found: {cwd}");
            }

            var args = $"-NoProfile -ExecutionPolicy Bypass -Command \"{command.Replace("\"", "`\"")}\"";
            var ok = ProcessRunner.RunProcess("powershell", args, workingDirectory, out var stdout, out var stderr);
            return ok ? ToolResponse.Ok(stdout) : ToolResponse.Fail(string.IsNullOrWhiteSpace(stderr) ? stdout : stdout + "\n" + stderr);
        }
    }
}