# MCA Offline Coding Assistant

This is a standalone WinForms .NET 8 application scaffold for an offline coding assistant. It includes:

- VS Code Copilot-like UI for interacting with models
- Model manager (downloads models into `models` subfolder)
- System prompt editor
- Ability to run `dotnet` commands (asks permission before running)
- Simple project scaffolding based on short natural-language prompts

Build and run:

```powershell
dotnet build MCA.Assistant.csproj -c Release
dotnet run --project MCA.Assistant.csproj
```

Models are not automatically downloaded unless you provide valid download URLs in the `ModelManager` entries.

Integrating a local llama.cpp .NET host (optional)
 - To enable in-process hosting via a NuGet wrapper, install a compatible package (example: `LlamaSharp`) into the project:

```powershell
dotnet add package LlamaSharp
```

The app will attempt to bind to a managed host at runtime via reflection; if a managed package is not present it will fall back to an external host binary `tools\llama_dotnet_host.exe` that accepts prompts on stdin and writes results to stdout.

Models folder
- Download models into the `models` subfolder. The `Model Manager` UI lets you set download URLs and download models with a progress bar.
- To keep the app fully offline, download models once on a machine with network access and then move the `.gguf` files into `D:\VSCodeRepo\MCA\models`.
