using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class DeletePathTool : IAssistantTool
    {
        public string Name => "workspace.delete_path";
        public string Description => "Delete a file or folder recursively inside the workspace.";
        public string Usage => "{\"tool\":\"workspace.delete_path\",\"arguments\":{\"path\":\"calculator\"}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            var path = arguments.GetString("path");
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
                File.Delete(fullPath);
                return ToolResponse.Ok($"Deleted file: {fullPath}");
            }

            if (Directory.Exists(fullPath))
            {
                Directory.Delete(fullPath, true);
                return ToolResponse.Ok($"Deleted folder: {fullPath}");
            }

            return ToolResponse.Fail($"Path not found: {fullPath}");
        }
    }
}