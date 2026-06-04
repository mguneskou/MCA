using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LLama;
using LLama.Common;

namespace MCA.Assistant
{
    // Fallback host that can call an external host executable if present.
    // Place a compatible host binary at tools\llama_dotnet_host.exe which accepts two args: <modelPath> and <timeoutSec>
    // and reads the prompt from stdin, writing output to stdout.
    public class LlamaHost : IDisposable
    {
        private string HostExe => System.IO.Path.Combine(AppContext.BaseDirectory, "tools", "llama_dotnet_host.exe");
        private string? modelPath;
        private LLamaWeights? weights;
        private StatelessExecutor? executor;

        public bool IsAvailable => executor != null || System.IO.File.Exists(HostExe);
        public string LastError { get; private set; } = string.Empty;

        public bool LoadModel(string path)
        {
            if (!System.IO.File.Exists(path))
            {
                LastError = "Model file not found: " + path;
                return false;
            }
            try
            {
                weights?.Dispose();

                modelPath = path;
                var modelParams = new ModelParams(path)
                {
                    ContextSize = 8192,
                    BatchSize = 512,
                    UBatchSize = 512,
                    Threads = Environment.ProcessorCount,
                    BatchThreads = Environment.ProcessorCount,
                    UseMemorymap = true,
                    UseDirectIO = false,
                    UseMemoryLock = false
                };

                weights = LLamaWeights.LoadFromFile(modelParams);
                executor = new StatelessExecutor(weights, modelParams, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
                LastError = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LastError = "Managed host load failed: " + ex.Message;
                return false;
            }
        }

        public string RunPrompt(string prompt, int timeoutSec = 120)
        {
            return RunPromptAsync(prompt, timeoutSec, CancellationToken.None).GetAwaiter().GetResult();
        }

        public async Task<string> RunPromptAsync(string prompt, int timeoutSec, CancellationToken cancellationToken)
        {
            if (executor != null)
            {
                try
                {
                    var inferenceParams = new InferenceParams
                    {
                        MaxTokens = Math.Max(96, Math.Min(384, timeoutSec * 2)),
                        DecodeSpecialTokens = false,
                        TokensKeep = 0
                    };

                    var output = new StringBuilder();
                    await foreach (var chunk in executor.InferAsync(prompt, inferenceParams, cancellationToken))
                    {
                        if (!string.IsNullOrEmpty(chunk))
                        {
                            output.Append(chunk);
                        }
                    }

                    return output.ToString();
                }
                catch (Exception ex)
                {
                    LastError = "Managed host run failed: " + ex.Message;
                    // fall through to external host
                }
            }

            // external host fallback
            if (!System.IO.File.Exists(HostExe)) return "No host available.";
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = HostExe,
                    Arguments = $"--timeout {timeoutSec}",
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var p = System.Diagnostics.Process.Start(psi)!;
                using var registration = cancellationToken.Register(() =>
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.Kill(true);
                        }
                    }
                    catch { }
                });

                p.StandardInput.Write(prompt);
                p.StandardInput.Close();
                var outTask = p.StandardOutput.ReadToEndAsync();
                var errTask = p.StandardError.ReadToEndAsync();
                var exitTask = p.WaitForExitAsync(cancellationToken);
                var timeoutTask = Task.Delay(timeoutSec * 1000, cancellationToken);
                var completed = await Task.WhenAny(exitTask, timeoutTask);
                if (completed == timeoutTask)
                {
                    p.Kill(true);
                    return "Host timeout";
                }
                await exitTask;
                var output = await outTask;
                var err = await errTask;
                if (!string.IsNullOrEmpty(err)) LastError = err;
                return output;
            }
            catch (OperationCanceledException)
            {
                return "Generation stopped.";
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return "Host execution failed: " + ex.Message;
            }
        }

        public void Dispose()
        {
            executor = null;
            weights?.Dispose();
            weights = null;
            modelPath = null;
        }
    }
}
