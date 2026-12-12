using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Sufler.Core;

namespace Sufler.Grammar;

// Client of the local LanguageTool HTTP server (API v2).
public sealed class LanguageToolClient : IDisposable
{
    private readonly HttpClient _http;

    public LanguageToolClient(int port)
    {
        var handler = new SocketsHttpHandler { UseProxy = false };
        _http = new HttpClient(handler)
        {
            BaseAddress = new Uri($"http://127.0.0.1:{port}/"),
            Timeout = TimeSpan.FromSeconds(20)
        };
    }

    public async Task<bool> IsAliveAsync(CancellationToken token)
    {
        try
        {
            using var response = await _http.GetAsync("v2/languages", token);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException) when (!token.IsCancellationRequested)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<GrammarMatch>> CheckAsync
    (
        string text,
        string language,
        IReadOnlyCollection<string> disabledRules,
        CancellationToken token
    )
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("text", text),
            new("language", language)
        };
        if (disabledRules.Count > 0)
        {
            form.Add(new("disabledRules", string.Join(",", disabledRules)));
        }
        using var content = new FormUrlEncodedContent(form);
        using var response = await _http.PostAsync("v2/check", content, token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        return ParseMatches(document.RootElement);
    }

    public static IReadOnlyList<GrammarMatch> ParseMatches(JsonElement root)
    {
        var result = new List<GrammarMatch>();
        if (!root.TryGetProperty("matches", out var matches) || matches.ValueKind != JsonValueKind.Array)
        {
            return result;
        }
        foreach (var match in matches.EnumerateArray())
        {
            var replacements = new List<string>();
            if (match.TryGetProperty("replacements", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    var value = GetString(item, "value");
                    if (value.Length > 0 || item.TryGetProperty("value", out _))
                    {
                        replacements.Add(value);
                    }
                }
            }
            var ruleId = match.TryGetProperty("rule", out var rule) ? GetString(rule, "id") : string.Empty;
            result.Add
            (
                new GrammarMatch
                (
                    GetInt(match, "offset"),
                    GetInt(match, "length"),
                    GetString(match, "message"),
                    GetString(match, "shortMessage"),
                    replacements,
                    ruleId
                )
            );
        }
        return result;
    }

    public void Dispose()
    {
        _http.Dispose();
    }

    private static string GetString(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() ?? string.Empty;
        }
        return string.Empty;
    }

    private static int GetInt(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var number))
        {
            return number;
        }
        return -1;
    }
}
