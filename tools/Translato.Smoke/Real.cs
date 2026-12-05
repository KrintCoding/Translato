using System.Text;
using System.Text.Json;
using Translato.Core;
using Translato.Translation;

namespace Translato.Smoke;

public sealed class Real(string cachePath, int budget)
{
    private sealed class Store
    {
        public int Spent { get; set; }
        public Dictionary<string, string> Items { get; set; } = [];
    }

    private readonly Store _store = File.Exists(cachePath)
        ? JsonSerializer.Deserialize<Store>(File.ReadAllText(cachePath)) ?? new Store()
        : new Store();

    private ITranslator? _deepl;

    public int Spent => _store.Spent;

    private static string Key(string src, string tgt, string text) => $"{src}|{tgt}|{text}";

    public async Task<TranslationOutcome> TranslateAsync(IReadOnlyList<string> texts, string src, string tgt)
    {
        var result = new string[texts.Count];
        var failed = new bool[texts.Count];
        var todo = texts.Where(t => !_store.Items.ContainsKey(Key(src, tgt, t))).Distinct().ToList();
        string? error = null;
        if (todo.Count > 0)
        {
            int cost = todo.Sum(t => t.Length);
            if (_store.Spent + cost > budget) error = $"budget: {_store.Spent}+{cost} > {budget}";
            else
            {
                try
                {
                    _deepl ??= TranslationService.Create("deepl", new AppSettings());
                    var done = await _deepl.TranslateAsync(todo, src, tgt, CancellationToken.None);
                    _store.Spent += cost;
                    for (int i = 0; i < todo.Count; i++) _store.Items[Key(src, tgt, todo[i])] = done[i];
                    File.WriteAllText(cachePath, JsonSerializer.Serialize(_store, new JsonSerializerOptions
                    {
                        WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                    }), Encoding.UTF8);
                }
                catch (Exception e)
                {
                    error = e.Message;
                }
            }
        }
        for (int i = 0; i < texts.Count; i++)
        {
            if (_store.Items.TryGetValue(Key(src, tgt, texts[i]), out var hit)) result[i] = hit;
            else
            {
                result[i] = Fake.Translate(texts[i], src, tgt);
                failed[i] = true;
            }
        }
        return new TranslationOutcome { Texts = result, Failed = failed, Error = error, ProviderName = "deepl" };
    }
}
