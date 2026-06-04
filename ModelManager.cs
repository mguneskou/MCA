using System.Collections.Generic;

namespace MCA.Assistant
{
    public class ModelInfo
    {
        public string Name { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string SizeApprox { get; set; } = string.Empty;
        public string License { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DownloadUrl { get; set; } = string.Empty;
    }

    public static class ModelManager
    {
        private static string ModelsJsonPath => System.IO.Path.Combine(AppContext.BaseDirectory, "models.json");

        public static List<ModelInfo> GetModels()
        {
            // load overrides from models.json if present
            try
            {
                if (System.IO.File.Exists(ModelsJsonPath))
                {
                    var json = System.IO.File.ReadAllText(ModelsJsonPath);
                    var list = System.Text.Json.JsonSerializer.Deserialize<List<ModelInfo>>(json);
                    if (list != null && list.Count > 0) return list;
                }
            }
            catch { }

            return new List<ModelInfo>
            {
                new ModelInfo
                {
                    Name = "CodeLlama-Instruct-13B (q4_0)",
                    FileName = "codellama-instruct-13b-q4_0.gguf",
                    SizeApprox = "~13-16 GB (q4_0) depending on tokenizer",
                    License = "Apache-2.0 (check model-specific license)",
                    Description = "Instruction-tuned Code Llama variant optimized for coding tasks.",
                    DownloadUrl = ""
                },
                new ModelInfo
                {
                    Name = "Qwen2.5-Coder-7B-Instruct (q4_0)",
                    FileName = "qwen2.5-coder-7b-instruct-q4_0.gguf",
                    SizeApprox = "~4-5 GB (quantized)",
                    License = "Apache-2.0 / model-specific terms (check release)",
                    Description = "Strong open coding model with good instruction following and code generation.",
                    DownloadUrl = ""
                },
                new ModelInfo
                {
                    Name = "StarCoder (q4_0)",
                    FileName = "starcoder-q4_0.gguf",
                    SizeApprox = "~4-5 GB (quantized)",
                    License = "BigCode OpenRAIL / model-specific terms (check release)",
                    Description = "Earlier code-focused model kept here for comparison with Qwen.",
                    DownloadUrl = ""
                },
                new ModelInfo
                {
                    Name = "MPT-7B-Instruct (q4_0)",
                    FileName = "mpt-7b-instruct-q4_0.gguf",
                    SizeApprox = "~4-8 GB (quantized)",
                    License = "Apache-2.0 / mosaic-specific license",
                    Description = "Compact instruction-following model suitable for CPU use.",
                    DownloadUrl = ""
                },
                new ModelInfo
                {
                    Name = "Llama-2-7B (q4_0)",
                    FileName = "llama-2-7b-q4_0.gguf",
                    SizeApprox = "~3-5 GB (quantized)",
                    License = "Llama 2 license — check Meta's terms",
                    Description = "Lighter Llama-2 variant balanced for instruction tasks.",
                    DownloadUrl = ""
                },
                new ModelInfo
                {
                    Name = "Falcon-7B-Instruct (q4_0)",
                    FileName = "falcon-7b-instruct-q4_0.gguf",
                    SizeApprox = "~3-6 GB (quantized)",
                    License = "Apache-2.0 or similar (check release)",
                    Description = "Strong instruction baseline, good on code prompts with adapters.",
                    DownloadUrl = ""
                },
                new ModelInfo
                {
                    Name = "Replit Code Llama (if available)",
                    FileName = "replit-codellama-q4_0.gguf",
                    SizeApprox = "~6-12 GB",
                    License = "Replit-specific license (check)",
                    Description = "Recent code-focused variant with good code understanding.",
                    DownloadUrl = ""
                }
            };
        }

        public static string GetModelsJsonPath() => ModelsJsonPath;
        public static bool ModelsJsonExists() => System.IO.File.Exists(ModelsJsonPath);

        public static void SaveModels(List<ModelInfo> models)
        {
            try
            {
                var json = System.Text.Json.JsonSerializer.Serialize(models, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(ModelsJsonPath, json);
            }
            catch { }
        }
    }
}
