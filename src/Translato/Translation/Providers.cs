using Translato.Core;

namespace Translato.Translation;

[Flags]
public enum ProviderFields
{
    None = 0,
    Key = 1,
    Email = 2,
    Region = 4,
    Url = 16,
    Model = 32,
}

public sealed record ProviderInfo(
    string Id,
    ProviderFields Fields,
    bool KeyOptional = false,
    string? KeyUrl = null,
    string? DefaultModel = null,
    string? DefaultUrl = null)
{
    public string Name => Loc.T($"provider.{Id}.name");
    public string Description => Loc.T($"provider.{Id}.desc");
    public string? KeyUrlText => KeyUrl == null ? null : Loc.T($"provider.{Id}.link");

    public bool Has(ProviderFields f) => (Fields & f) != 0;
    public bool NeedsKey => Has(ProviderFields.Key) && !KeyOptional;
    public override string ToString() => Name;
}

public static class ProviderCatalog
{
    public static readonly IReadOnlyList<ProviderInfo> All =
    [
        new("mymemory", ProviderFields.Email, KeyUrl: "https://mymemory.translated.net/doc/usagelimits.php"),
        new("deepl", ProviderFields.Key, KeyUrl: "https://www.deepl.com/your-account/keys"),
        new("azure", ProviderFields.Key | ProviderFields.Region,
            KeyUrl: "https://portal.azure.com/#create/Microsoft.CognitiveServicesTextTranslation"),
        new("google", ProviderFields.Key, KeyUrl: "https://console.cloud.google.com/apis/credentials"),
        new("libre", ProviderFields.Url | ProviderFields.Key, KeyOptional: true,
            KeyUrl: "https://github.com/LibreTranslate/LibreTranslate", DefaultUrl: "https://libretranslate.com"),
        new("openai", ProviderFields.Key | ProviderFields.Model, KeyUrl: "https://platform.openai.com/api-keys",
            DefaultModel: "gpt-5-mini"),
        new("anthropic", ProviderFields.Key | ProviderFields.Model, KeyUrl: "https://console.anthropic.com/settings/keys",
            DefaultModel: "claude-haiku-5-5"),
        new("gemini", ProviderFields.Key | ProviderFields.Model, KeyUrl: "https://aistudio.google.com/apikey",
            DefaultModel: "gemini-flash-latest"),
        new("openrouter", ProviderFields.Key | ProviderFields.Model, KeyUrl: "https://openrouter.ai/keys",
            DefaultModel: "openai/gpt-5-mini"),
        new("ollama", ProviderFields.Url | ProviderFields.Model, KeyUrl: "https://ollama.com/download",
            DefaultModel: "qwen3:4b", DefaultUrl: "http://localhost:11434"),
        new("custom", ProviderFields.Url | ProviderFields.Key | ProviderFields.Model, KeyOptional: true,
            DefaultUrl: "http://localhost:1234/v1"),
    ];

    public static ProviderInfo Get(string id) => All.FirstOrDefault(p => p.Id == id) ?? All[0];
}
