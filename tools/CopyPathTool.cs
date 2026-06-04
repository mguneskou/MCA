using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class CopyPathTool : IAssistantTool
    {
        public string Name => "workspace.copy_path";
        public string Description => "Copy a file or folder inside the workspace to another location.";
        public string Usage => "{\"tool\":\"workspace.copy_path\",\"arguments\":{\"path\":\"src/a.txt\",\"destination\":\"backup/a.txt\"}}";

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

            if (File.Exists(fullPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fullDestination) ?? context.WorkspaceFolder);
                File.Copy(fullPath, fullDestination, true);
                return ToolResponse.Ok($"Copied file to: {fullDestination}");
            }

            if (Directory.Exists(fullPath))
            {
                CopyDirectory(fullPath, fullDestination);
                return ToolResponse.Ok($"Copied folder to: {fullDestination}");
            }

            return ToolResponse.Fail($"Path not found: {fullPath}");
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            }

            foreach (var directory in Directory.GetDirectories(source))
            {
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
            }
        }
    }
}