using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class SearchTextTool : IAssistantTool
    {
        public string Name => "workspace.search_text";
        public string Description => "Search for a text fragment across workspace files.";
        public string Usage => "{\"tool\":\"workspace.search_text\",\"arguments\":{\"query\":\"TODO\",\"path\":\".\",\"maxResults\":20}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            if (!context.HasWorkspace)
            {
                return ToolResponse.Fail("No workspace loaded.");
            }

            var query = arguments.GetString("query");
            if (string.IsNullOrWhiteSpace(query))
            {
                return ToolResponse.Fail("Query is required.");
            }

            var path = arguments.GetString("path", ".");
            var maxResults = Math.Max(1, arguments.GetInt32("maxResults", 20));
            var root = context.ResolvePath(path);
            if (!context.IsInsideWorkspace(root) || !Directory.Exists(root))
            {
                return ToolResponse.Fail($"Directory not found: {path}");
            }

            var results = new List<object>();
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                if (results.Count >= maxResults)
                {
                    break;
                }

                string[] lines;
                try
                {
                    lines = File.ReadAllLines(file);
                }
                catch
                {
                    continue;
                }

                for (var index = 0; index < lines.Length && results.Count < maxResults; index++)
                {
                    if (!lines[index].Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    results.Add(new
                    {
                        file,
                        line = index + 1,
                        text = lines[index].Trim()
                    });
                }
            }

            return ToolResponse.Ok($"Found {results.Count} match(es).", results);
        }
    }
}