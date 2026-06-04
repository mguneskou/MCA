using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class ReadFileTool : IAssistantTool
    {
        public string Name => "workspace.read_file";
        public string Description => "Read a text file from the workspace, optionally by line range.";
        public string Usage => "{\"tool\":\"workspace.read_file\",\"arguments\":{\"path\":\"src/app.cs\",\"startLine\":1,\"endLine\":200}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            if (!context.HasWorkspace)
            {
                return ToolResponse.Fail("No workspace loaded.");
            }

            var path = arguments.GetString("path");
            if (string.IsNullOrWhiteSpace(path))
            {
                return ToolResponse.Fail("Path is required.");
            }

            var fullPath = context.ResolvePath(path);
            if (!context.IsInsideWorkspace(fullPath) || !File.Exists(fullPath))
            {
                return ToolResponse.Fail($"File not found: {path}");
            }

            var startLine = Math.Max(1, arguments.GetInt32("startLine", 1));
            var endLine = Math.Max(startLine, arguments.GetInt32("endLine", startLine + 200));
            var lines = File.ReadAllLines(fullPath).Skip(startLine - 1).Take(endLine - startLine + 1).ToArray();
            return ToolResponse.Ok($"Read {lines.Length} line(s) from {fullPath}", new { path = fullPath, startLine, endLine, content = string.Join(Environment.NewLine, lines) });
        }
    }
}