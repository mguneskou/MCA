using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed record ToolRequest(string Tool, JsonElement Arguments);

    internal sealed record ToolResponse(bool Success, string Message, object? Data = null)
    {
        public static ToolResponse Ok(string message, object? data = null) => new ToolResponse(true, message, data);
        public static ToolResponse Fail(string message) => new ToolResponse(false, message);
    }

    internal sealed class AssistantToolContext
    {
        public AssistantToolContext(string workspaceFolder, string? chatHistoryFile)
        {
            WorkspaceFolder = workspaceFolder;
            ChatHistoryFile = chatHistoryFile;
        }

        public string WorkspaceFolder { get; }
        public string? ChatHistoryFile { get; }

        public bool HasWorkspace => !string.IsNullOrWhiteSpace(WorkspaceFolder) && Directory.Exists(WorkspaceFolder);

        public string ResolvePath(string relativeOrAbsolutePath)
        {
            if (Path.IsPathRooted(relativeOrAbsolutePath) || !HasWorkspace)
            {
                return Path.GetFullPath(relativeOrAbsolutePath);
            }

            return Path.GetFullPath(Path.Combine(WorkspaceFolder, relativeOrAbsolutePath));
        }

        public bool IsInsideWorkspace(string path)
        {
            if (!HasWorkspace)
            {
                return false;
            }

            var workspaceRoot = Path.GetFullPath(WorkspaceFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(workspaceRoot, StringComparison.OrdinalIgnoreCase) || string.Equals(fullPath.TrimEnd(Path.DirectorySeparatorChar), workspaceRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
        }
    }

    internal interface IAssistantTool
    {
        string Name { get; }
        string Description { get; }
        string Usage { get; }
        ToolResponse Execute(AssistantToolContext context, JsonElement arguments);
    }

    internal sealed class AssistantToolRegistry
    {
        private readonly Dictionary<string, IAssistantTool> tools = new(StringComparer.OrdinalIgnoreCase);

        public AssistantToolRegistry Register(IAssistantTool tool)
        {
            tools[tool.Name] = tool;
            return this;
        }

        public bool TryExecute(string toolName, AssistantToolContext context, JsonElement arguments, out ToolResponse response)
        {
            if (tools.TryGetValue(toolName, out var tool))
            {
                response = tool.Execute(context, arguments);
                return true;
            }

            response = ToolResponse.Fail($"Unknown tool: {toolName}");
            return false;
        }

        public string BuildToolReference()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Available tools:");
            foreach (var tool in tools.Values.OrderBy(tool => tool.Name))
            {
                sb.AppendLine($"- {tool.Name}: {tool.Description}");
                sb.AppendLine($"  Usage: {tool.Usage}");
            }

            sb.AppendLine();
            sb.AppendLine("Tool call format:");
            sb.AppendLine("{\"tool\":\"tool.name\",\"arguments\":{...}}");
            sb.AppendLine("If a tool is required, output only the JSON object and nothing else.");
            return sb.ToString();
        }

        public static bool TryParseToolRequest(string response, out ToolRequest? request)
        {
            request = null;
            if (string.IsNullOrWhiteSpace(response))
            {
                return false;
            }

            var trimmed = response.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                var firstNewLine = trimmed.IndexOf('\n');
                if (firstNewLine >= 0)
                {
                    trimmed = trimmed.Substring(firstNewLine + 1);
                }

                if (trimmed.EndsWith("```", StringComparison.Ordinal))
                {
                    trimmed = trimmed.Substring(0, trimmed.Length - 3);
                }

                trimmed = trimmed.Trim();
            }

            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                if (!doc.RootElement.TryGetProperty("tool", out var toolProp) || toolProp.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                if (!doc.RootElement.TryGetProperty("arguments", out var argsProp))
                {
                    using var emptyArgsDoc = JsonDocument.Parse("{}");
                    argsProp = emptyArgsDoc.RootElement.Clone();
                }

                request = new ToolRequest(toolProp.GetString() ?? string.Empty, argsProp.Clone());
                return !string.IsNullOrWhiteSpace(request.Tool);
            }
            catch
            {
                return false;
            }
        }

        public IEnumerable<IAssistantTool> AllTools => tools.Values.OrderBy(tool => tool.Name);
    }

    internal static class ToolJsonExtensions
    {
        public static string GetString(this JsonElement arguments, string name, string defaultValue = "")
        {
            return arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? defaultValue
                : defaultValue;
        }

        public static int GetInt32(this JsonElement arguments, string name, int defaultValue)
        {
            return arguments.TryGetProperty(name, out var value) && value.TryGetInt32(out var number)
                ? number
                : defaultValue;
        }

        public static bool GetBoolean(this JsonElement arguments, string name, bool defaultValue)
        {
            return arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True
                ? true
                : arguments.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.False
                    ? false
                    : defaultValue;
        }

        public static List<string> GetStringArray(this JsonElement arguments, string name)
        {
            if (!arguments.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
            {
                return new List<string>();
            }

            var items = new List<string>();
            foreach (var item in value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var text = item.GetString();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        items.Add(text);
                    }
                }
            }

            return items;
        }

        public static JsonElement GetObjectOrEmpty(this JsonElement arguments, string name)
        {
            if (arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object)
            {
                return value;
            }

            using var doc = JsonDocument.Parse("{}");
            return doc.RootElement.Clone();
        }
    }
}