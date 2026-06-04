using System.Text.Json;

namespace MCA.Assistant
{
    internal sealed class RunDotNetTool : IAssistantTool
    {
        public string Name => "dotnet.run";
        public string Description => "Run a dotnet command in the active workspace.";
        public string Usage => "{\"tool\":\"dotnet.run\",\"arguments\":{\"args\":\"build\"}}";

        public ToolResponse Execute(AssistantToolContext context, JsonElement arguments)
        {
            if (!context.HasWorkspace)
            {
                return ToolResponse.Fail("No workspace loaded.");
            }

            var args = arguments.GetString("args");
            if (string.IsNullOrWhiteSpace(args))
            {
                return ToolResponse.Fail("Arguments are required.");
            }

            var ok = ProcessRunner.RunDotnetCommand(args, context.WorkspaceFolder, out var stdout, out var stderr);
            var message = string.IsNullOrWhiteSpace(stderr) ? stdout : stdout + "\n" + stderr;
            return ok ? ToolResponse.Ok(message) : ToolResponse.Fail(message);
        }
    }
}