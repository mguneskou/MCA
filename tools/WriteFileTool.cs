using System;
using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class WriteFileTool : IAssistantTool
    {
        public string Name => "workspace.write_file";
        public string Description => "Write text to a workspace file, creating parent directories if needed.";
        public string Usage => "{\"tool\":\"workspace.write_file\",\"arguments\":{\"path\":\"src/app.cs\",\"content\":\"...\",\"overwrite\":true}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            if (!context.HasWorkspace)
            {
                return ToolResponse.Fail("No workspace loaded.");
            }

            var path = arguments.GetString("path");
            var content = arguments.GetString("content");
            var overwrite = arguments.GetBoolean("overwrite", true);
            if (string.IsNullOrWhiteSpace(path))
            {
                return ToolResponse.Fail("Path is required.");
            }

            var fullPath = context.ResolvePath(path);
            if (!context.IsInsideWorkspace(fullPath))
            {
                return ToolResponse.Fail("Path is outside the workspace.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? context.WorkspaceFolder);
            if (!overwrite && File.Exists(fullPath))
            {
                return ToolResponse.Fail($"File already exists: {fullPath}");
            }

            File.WriteAllText(fullPath, content ?? string.Empty);
            return ToolResponse.Ok($"Wrote file: {fullPath}");
        }
    }
}