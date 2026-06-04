using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class MovePathTool : IAssistantTool
    {
        public string Name => "workspace.move_path";
        public string Description => "Move a file or folder inside the workspace.";
        public string Usage => "{\"tool\":\"workspace.move_path\",\"arguments\":{\"path\":\"src/a.txt\",\"destination\":\"archive/a.txt\"}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            var path = arguments.GetString("path");
            var destination = arguments.GetString("destination");
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(destination))
            {
                return ToolResponse.Fail("Path and destination are required.");
            }

            var fullPath = context.ResolvePath(path);
            var fullDestination = context.ResolvePath(destination);
            if (!context.IsInsideWorkspace(fullPath) || !context.IsInsideWorkspace(fullDestination))
            {
                return ToolResponse.Fail("Paths must be inside the workspace.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(fullDestination) ?? context.WorkspaceFolder);
            if (File.Exists(fullPath))
            {
                File.Move(fullPath, fullDestination, true);
                return ToolResponse.Ok($"Moved file to: {fullDestination}");
            }

            if (Directory.Exists(fullPath))
            {
                Directory.Move(fullPath, fullDestination);
                return ToolResponse.Ok($"Moved folder to: {fullDestination}");
            }

            return ToolResponse.Fail($"Path not found: {fullPath}");
        }
    }
}