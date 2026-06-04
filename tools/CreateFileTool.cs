using System;
using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class CreateFileTool : IAssistantTool
    {
        public string Name => "workspace.create_file";
        public string Description => "Create a new file in the workspace without overwriting an existing one.";
        public string Usage => "{\"tool\":\"workspace.create_file\",\"arguments\":{\"path\":\"notes.txt\",\"content\":\"...\"}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            var path = arguments.GetString("path");
            var content = arguments.GetString("content");
            if (string.IsNullOrWhiteSpace(path))
            {
                return ToolResponse.Fail("Path is required.");
            }

            var fullPath = context.ResolvePath(path);
            if (!context.IsInsideWorkspace(fullPath))
            {
                return ToolResponse.Fail("Path is outside the workspace.");
            }

            if (File.Exists(fullPath))
            {
                return ToolResponse.Fail($"File already exists: {fullPath}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? context.WorkspaceFolder);
            File.WriteAllText(fullPath, content ?? string.Empty);
            return ToolResponse.Ok($"Created file: {fullPath}");
        }
    }
}