using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class ChatTranscriptEntry
    {
        public DateTime Timestamp { get; set; }
        public string Role { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    internal sealed class ChatHistoryCatalogItem
    {
        public ChatHistoryCatalogItem(ChatSessionRecord session)
        {
            Session = session;
            DisplayName = string.IsNullOrWhiteSpace(session.WorkspaceFolder)
                ? session.Title
                : $"{session.Title} ({Path.GetFileName(session.WorkspaceFolder)})";
        }

        public ChatSessionRecord Session { get; }
        public string DisplayName { get; }

        public override string ToString() => DisplayName;
    }
    
    internal sealed class ChatSessionRecord
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = "Chat";
        public string WorkspaceFolder { get; set; } = string.Empty;
        public string TranscriptPath { get; set; } = string.Empty;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    internal static class ChatHistoryCatalog
    {
        private static string IndexPath => Path.Combine(AppContext.BaseDirectory, "chat-history-index.json");
        private static string TranscriptRoot => Path.Combine(AppContext.BaseDirectory, "chat-history");

        public static List<ChatSessionRecord> LoadAll(string? legacyWorkspaceFolder = null)
        {
            var sessions = ReadIndex();
            var changed = false;

            if (!string.IsNullOrWhiteSpace(legacyWorkspaceFolder) && Directory.Exists(legacyWorkspaceFolder))
            {
                changed |= ImportLegacyWorkspaceSessions(sessions, legacyWorkspaceFolder);
            }

            if (changed)
            {
                SaveAll(sessions);
            }

            return sessions.OrderByDescending(session => session.UpdatedAtUtc).ThenBy(session => session.Title).ToList();
        }

        public static ChatSessionRecord CreateSession(string title, string workspaceFolder)
        {
            var session = CreateSessionInternal(title, workspaceFolder);
            UpsertSession(session);
            return session;
        }

        public static void UpsertSession(ChatSessionRecord session)
        {
            var sessions = ReadIndex();
            var index = sessions.FindIndex(existing => string.Equals(existing.Id, session.Id, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                sessions[index] = session;
            }
            else
            {
                sessions.Add(session);
            }

            SaveAll(sessions);
        }

        public static List<ChatTranscriptEntry> LoadTranscript(string file)
        {
            var entries = new List<ChatTranscriptEntry>();
            if (!File.Exists(file))
            {
                return entries;
            }

            var lines = File.ReadAllLines(file);
            var currentRole = string.Empty;
            var currentTimestamp = DateTime.Now;
            var currentMessage = new List<string>();
            foreach (var line in lines)
            {
                if (TryParseHeader(line, out var timestamp, out var role))
                {
                    if (!string.IsNullOrWhiteSpace(currentRole) || currentMessage.Count > 0)
                    {
                        entries.Add(new ChatTranscriptEntry
                        {
                            Timestamp = currentTimestamp,
                            Role = currentRole,
                            Message = string.Join(Environment.NewLine, currentMessage).TrimEnd()
                        });
                        currentMessage.Clear();
                    }

                    currentTimestamp = timestamp;
                    currentRole = role;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(currentRole) && string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                currentMessage.Add(line);
            }

            if (!string.IsNullOrWhiteSpace(currentRole) || currentMessage.Count > 0)
            {
                entries.Add(new ChatTranscriptEntry
                {
                    Timestamp = currentTimestamp,
                    Role = currentRole,
                    Message = string.Join(Environment.NewLine, currentMessage).TrimEnd()
                });
            }

            return entries.Where(entry => !string.IsNullOrWhiteSpace(entry.Role) || !string.IsNullOrWhiteSpace(entry.Message)).ToList();
        }

        public static void SaveTranscript(string file, string workspaceFolder, IEnumerable<ChatTranscriptEntry> entries, string title)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file) ?? TranscriptRoot);
            var orderedEntries = entries.OrderBy(entry => entry.Timestamp).ToList();
            var lines = new List<string>
            {
                $"# Chat {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                $"Title: {title}",
                $"Workspace: {workspaceFolder}",
                string.Empty
            };

            foreach (var entry in orderedEntries)
            {
                lines.Add($"[{entry.Timestamp:yyyy-MM-dd HH:mm:ss}] {entry.Role}");
                lines.Add(entry.Message);
                lines.Add(string.Empty);
            }

            File.WriteAllLines(file, lines);
        }

        public static void AppendTranscriptEntry(ChatSessionRecord session, ChatTranscriptEntry entry)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(session.TranscriptPath) ?? TranscriptRoot);
            if (!File.Exists(session.TranscriptPath))
            {
                SaveTranscript(session.TranscriptPath, session.WorkspaceFolder, Array.Empty<ChatTranscriptEntry>(), session.Title);
            }

            File.AppendAllText(session.TranscriptPath, $"[{entry.Timestamp:yyyy-MM-dd HH:mm:ss}] {entry.Role}\n{entry.Message}\n\n");
            session.UpdatedAtUtc = entry.Timestamp.ToUniversalTime();
            UpsertSession(session);
        }

        private static ChatSessionRecord CreateSessionInternal(string title, string workspaceFolder)
        {
            var normalizedTitle = string.IsNullOrWhiteSpace(title)
                ? (string.IsNullOrWhiteSpace(workspaceFolder) ? "Chat" : $"{Path.GetFileName(workspaceFolder)} Chat")
                : title;
            var session = new ChatSessionRecord
            {
                Id = Guid.NewGuid().ToString("N"),
                Title = normalizedTitle,
                WorkspaceFolder = workspaceFolder ?? string.Empty,
                TranscriptPath = GetTranscriptPath(Guid.NewGuid().ToString("N")),
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            };
            session.TranscriptPath = GetTranscriptPath(session.Id);
            return session;
        }

        private static string GetTranscriptPath(string id)
        {
            Directory.CreateDirectory(TranscriptRoot);
            return Path.Combine(TranscriptRoot, $"{id}.md");
        }

        private static List<ChatSessionRecord> ReadIndex()
        {
            try
            {
                if (!File.Exists(IndexPath))
                {
                    return new List<ChatSessionRecord>();
                }

                var json = File.ReadAllText(IndexPath);
                return JsonSerializer.Deserialize<List<ChatSessionRecord>>(json) ?? new List<ChatSessionRecord>();
            }
            catch
            {
                return new List<ChatSessionRecord>();
            }
        }

        public static void SaveAll(IEnumerable<ChatSessionRecord> sessions)
        {
            try
            {
                Directory.CreateDirectory(TranscriptRoot);
                var ordered = sessions.OrderByDescending(session => session.UpdatedAtUtc).ThenBy(session => session.Title).ToList();
                var json = JsonSerializer.Serialize(ordered, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(IndexPath, json);
            }
            catch
            {
            }
        }

        private static bool ImportLegacyWorkspaceSessions(List<ChatSessionRecord> sessions, string workspaceFolder)
        {
            var legacyHistoryFolder = Path.Combine(workspaceFolder, ".mca", "chat-history");
            if (!Directory.Exists(legacyHistoryFolder))
            {
                return false;
            }

            var legacyFiles = Directory.GetFiles(legacyHistoryFolder, "*.md", SearchOption.TopDirectoryOnly)
                .OrderBy(File.GetLastWriteTimeUtc)
                .ToList();
            if (legacyFiles.Count == 0)
            {
                return false;
            }

            foreach (var file in legacyFiles)
            {
                var title = Path.GetFileNameWithoutExtension(file);
                if (sessions.Any(session => string.Equals(session.WorkspaceFolder, workspaceFolder, StringComparison.OrdinalIgnoreCase) && string.Equals(session.Title, title, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var entries = LoadTranscript(file);
                var session = CreateSessionInternal(title, workspaceFolder);
                SaveTranscript(session.TranscriptPath, workspaceFolder, entries, session.Title);
                session.UpdatedAtUtc = File.GetLastWriteTimeUtc(file);
                sessions.Add(session);
            }
            return legacyFiles.Count > 0;
        }

        private static bool TryParseHeader(string line, out DateTime timestamp, out string role)
        {
            timestamp = DateTime.Now;
            role = string.Empty;
            if (!line.StartsWith("[", StringComparison.Ordinal) || !line.Contains("] "))
            {
                return false;
            }

            var end = line.IndexOf(']');
            if (end <= 1)
            {
                return false;
            }

            var stampText = line.Substring(1, end - 1);
            var roleText = line.Substring(end + 2).Trim();
            if (!DateTime.TryParse(stampText, out timestamp))
            {
                timestamp = DateTime.Now;
            }

            role = roleText;
            return !string.IsNullOrWhiteSpace(role);
        }
    }
}
