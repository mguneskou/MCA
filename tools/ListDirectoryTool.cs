using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class ListDirectoryTool : IAssistantTool
    {
        public string Name => "workspace.list_directory";
        public string Description => "List files and folders within a directory in the active workspace.";
        public string Usage => "{\"tool\":\"workspace.list_directory\",\"arguments\":{\"path\":\".\"}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            if (!context.HasWorkspace)
            {
                return ToolResponse.Fail("No workspace loaded.");
            }

            var path = arguments.GetString("path", ".");
            var fullPath = context.ResolvePath(path);
            if (!context.IsInsideWorkspace(fullPath) || !Directory.Exists(fullPath))
            {
                return ToolResponse.Fail($"Directory not found: {path}");
            }

            var entries = Directory.GetFileSystemEntries(fullPath)
                .Select(entry => Path.GetFileName(entry) + (Directory.Exists(entry) ? "/" : string.Empty))
                .OrderBy(entry => entry, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return ToolResponse.Ok($"Listed {entries.Count} item(s) from {fullPath}", new { path = fullPath, entries });
        }
    }
}