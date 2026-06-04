using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class LocatePathTool : IAssistantTool
    {
        public string Name => "system.locate";
        public string Description => "Locate files, folders, or programs across the PC by name.";
        public string Usage => "{ tool: system.locate, arguments: { query: python.exe, kind: program, roots: [C:\\, D:\\], maxResults: 20 } }";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            var query = arguments.GetString("query");
            if (string.IsNullOrWhiteSpace(query))
            {
                return ToolResponse.Fail("Query is required.");
            }

            var kind = arguments.GetString("kind", "all").ToLowerInvariant();
            var maxResults = Math.Max(1, arguments.GetInt32("maxResults", 50));
            var roots = arguments.GetStringArray("roots");
            var results = new List<object>();

            foreach (var root in GetSearchRoots(context, roots, kind))
            {
                if (results.Count >= maxResults)
                {
                    break;
                }

                try
                {
                    SearchRoot(root, query, kind, maxResults, results);
                }
                catch
                {
                    // Skip inaccessible roots.
                }
            }

            return ToolResponse.Ok($"Found {results.Count} match(es).", results);
        }

        private static IEnumerable<string> GetSearchRoots(AssistantToolContext context, IReadOnlyCollection<string> roots, string kind)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var root in roots)
            {
                try
                {
                    result.Add(Path.GetFullPath(root));
                }
                catch { }
            }

            if (result.Count == 0)
            {
                if (context.HasWorkspace)
                {
                    result.Add(context.WorkspaceFolder);
                }

                var envRoots = new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFilesX86)
                };

                foreach (var root in envRoots.Where(root => !string.IsNullOrWhiteSpace(root) && Directory.Exists(root)))
                {
                    result.Add(root);
                }

                foreach (var drive in DriveInfo.GetDrives().Where(drive => drive.IsReady && drive.DriveType == DriveType.Fixed))
                {
                    result.Add(drive.RootDirectory.FullName);
                }

                if (string.Equals(kind, "program", StringComparison.OrdinalIgnoreCase) || string.Equals(kind, "all", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var pathEntry in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (Directory.Exists(pathEntry))
                        {
                            result.Add(pathEntry);
                        }
                    }
                }
            }

            return result;
        }

        private static void SearchRoot(string root, string query, string kind, int maxResults, ICollection<object> results)
        {
            var option = SearchOption.TopDirectoryOnly;
            var queue = new Queue<string>();
            queue.Enqueue(root);

            while (queue.Count > 0 && results.Count < maxResults)
            {
                var current = queue.Dequeue();
                IEnumerable<string> entries;
                try
                {
                    entries = Directory.EnumerateFileSystemEntries(current, "*");
                }
                catch
                {
                    continue;
                }

                foreach (var entry in entries)
                {
                    if (results.Count >= maxResults)
                    {
                        break;
                    }

                    var name = Path.GetFileName(entry);
                    if (name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        var isFile = File.Exists(entry);
                        var isDirectory = Directory.Exists(entry);
                        var isProgram = isFile && IsProgramFile(entry);

                        if (kind == "file" && !isFile)
                        {
                            // skip
                        }
                        else if (kind == "folder" && !isDirectory)
                        {
                            // skip
                        }
                        else if (kind == "program" && !isProgram)
                        {
                            // skip
                        }
                        else
                        {
                            results.Add(new
                            {
                                path = entry,
                                kind = isDirectory ? "folder" : isProgram ? "program" : "file"
                            });
                        }
                    }

                    if (Directory.Exists(entry))
                    {
                        queue.Enqueue(entry);
                    }
                }
            }
        }

        private static bool IsProgramFile(string path)
        {
            var extension = Path.GetExtension(path);
            return extension.Equals(".exe", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".bat", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".ps1", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".com", StringComparison.OrdinalIgnoreCase);
        }
    }
}