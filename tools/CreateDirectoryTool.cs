using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class CreateDirectoryTool : IAssistantTool
    {
        public string Name => "workspace.create_directory";
        public string Description => "Create a directory inside the workspace.";
        public string Usage => "{\"tool\":\"workspace.create_directory\",\"arguments\":{\"path\":\"src/new-folder\"}}";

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

            Directory.CreateDirectory(fullPath);
            return ToolResponse.Ok($"Created directory: {fullPath}");
        }
    }
}