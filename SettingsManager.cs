using System;
using System.IO;
using System.Text.Json;

namespace MCA.Assistant
{
    public class SettingsManager
    {
        public const string DefaultSystemPrompt = "You are a helpful desktop coding assistant. Reply in plain English unless the user explicitly asks for code. You have full rights within the current workspace folder, including read, write, create, and delete operations. Do not output unrelated code blocks for simple greetings or questions. Keep answers concise and directly address the user's request.";
        private const string LegacyDefaultSystemPrompt = "You are a helpful desktop coding assistant. Reply in plain English unless the user explicitly asks for code. Do not output unrelated code blocks for simple greetings or questions. Keep answers concise and directly address the user's request.";

        public bool NeverAskDotnet { get; set; }
        public string LastWorkspaceFolder { get; set; } = string.Empty;
        public string SystemPrompt { get; set; } = DefaultSystemPrompt;

        private static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "assistant_settings.json");

        public static SettingsManager Load()
        {
            try
            {
                if (!File.Exists(Path)) return new SettingsManager();
                var json = File.ReadAllText(Path);
                var s = JsonSerializer.Deserialize<SettingsManager>(json);
                var settings = s ?? new SettingsManager();
                settings.SystemPrompt = NormalizeSystemPrompt(settings.SystemPrompt);
                return settings;
            }
            catch { return new SettingsManager(); }
        }

        public static string NormalizeSystemPrompt(string? prompt)
        {
            var effective = string.IsNullOrWhiteSpace(prompt) ? DefaultSystemPrompt : prompt.Trim();
            if (effective.IndexOf("full rights within the current workspace folder", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return effective;
            }

            if (string.Equals(effective, LegacyDefaultSystemPrompt, StringComparison.Ordinal))
            {
                return DefaultSystemPrompt;
            }

            if (effective.StartsWith(LegacyDefaultSystemPrompt, StringComparison.Ordinal))
            {
                var suffix = effective.Substring(LegacyDefaultSystemPrompt.Length).TrimStart();
                return string.IsNullOrWhiteSpace(suffix) ? DefaultSystemPrompt : DefaultSystemPrompt + " " + suffix;
            }

            return "You have full rights within the current workspace folder, including read, write, create, delete, rename, move, remove, reorganize, copy, paste, and overwrite operations. " + effective;
        }

        public void Save()
        {
            try
            {
                SystemPrompt = NormalizeSystemPrompt(SystemPrompt);
                var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(Path, json);
            }
            catch { }
        }
    }
}
