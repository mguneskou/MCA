using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class WorkspaceInfoTool : IAssistantTool
    {
        public string Name => "workspace.info";
        public string Description => "Summarize the active workspace folder, recent progress, and top-level files.";
        public string Usage => "{\"tool\":\"workspace.info\",\"arguments\":{}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            if (!context.HasWorkspace)
            {
                return ToolResponse.Fail("No workspace loaded.");
            }

            var files = Directory.GetFiles(context.WorkspaceFolder, "*", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Take(20)
                .ToList();

            var data = new Dictionary<string, object?>
            {
                ["workspaceFolder"] = context.WorkspaceFolder,
                ["fileCount"] = files.Count,
                ["files"] = files
            };

            return ToolResponse.Ok($"Workspace: {Path.GetFileName(context.WorkspaceFolder)}", data);
        }
    }
}