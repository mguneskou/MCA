using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class RenamePathTool : IAssistantTool
    {
        public string Name => "workspace.rename_path";
        public string Description => "Rename a file or folder inside the workspace.";
        public string Usage => "{\"tool\":\"workspace.rename_path\",\"arguments\":{\"path\":\"old.txt\",\"newPath\":\"new.txt\"}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            var path = arguments.GetString("path");
            var newPath = arguments.GetString("newPath");
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(newPath))
            {
                return ToolResponse.Fail("Path and newPath are required.");
            }

            var fullPath = context.ResolvePath(path);
            var fullNewPath = context.ResolvePath(newPath);
            if (!context.IsInsideWorkspace(fullPath) || !context.IsInsideWorkspace(fullNewPath))
            {
                return ToolResponse.Fail("Paths must be inside the workspace.");
            }

            if (File.Exists(fullPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fullNewPath) ?? context.WorkspaceFolder);
                File.Move(fullPath, fullNewPath, true);
                return ToolResponse.Ok($"Renamed file to: {fullNewPath}");
            }

            if (Directory.Exists(fullPath))
            {
                Directory.Move(fullPath, fullNewPath);
                return ToolResponse.Ok($"Renamed folder to: {fullNewPath}");
            }

            return ToolResponse.Fail($"Path not found: {fullPath}");
        }
    }
}