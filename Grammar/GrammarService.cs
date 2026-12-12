using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Sufler.Core;

namespace Sufler.Grammar;

internal sealed class GrammarService : IDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(2);
    private LanguageToolServer? _server;
    private LanguageToolClient? _client;
    private CancellationTokenSource? _startCancellation;

    public event Action? StateChanged;

    public bool IsReady { get; private set; }

    public bool IsStarting { get; private set; }

    public string? LastError { get; private set; }

    public async Task StartAsync(int memoryMb, IReadOnlyCollection<string> warmupLanguages)
    {
        if (IsReady || IsStarting)
        {
            return;
        }
        var java = LanguageToolInstaller.FindJava();
        var jar = LanguageToolInstaller.FindServerJar();
        if (java == null || jar == null)
        {
            LastError = "LanguageTool is not installed";
            return;
        }
        IsStarting = true;
        LastError = null;
        StateChanged?.Invoke();
        _startCancellation = new CancellationTokenSource();
        var token = _startCancellation.Token;
        try
        {
            var server = new LanguageToolServer();
            _server = server;
            server.Start(java, jar, memoryMb);
            var client = new LanguageToolClient(server.Port);
            _client = client;
            var deadline = DateTime.UtcNow + StartTimeout;
            while (!await client.IsAliveAsync(token))
            {
                if (server.HasExited || DateTime.UtcNow > deadline)
                {
                    throw new InvalidOperationException("LanguageTool server did not start");
                }
                await Task.Delay(500, token);
            }
            IsReady = true;
            IsStarting = false;
            StateChanged?.Invoke();
            Log.Info("LanguageTool is ready");
            await WarmUpAsync(client, warmupLanguages, token);
        }
        catch (OperationCanceledException)
        {
            StopCore();
        }
        catch (Exception ex)
        {
            Log.Error("LanguageTool start failed", ex);
            LastError = ex.Message;
            StopCore();
        }
        finally
        {
            IsStarting = false;
            StateChanged?.Invoke();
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
        var client = _client;
        if (!IsReady || client == null)
        {
            return [];
        }
        try
        {
            return await client.CheckAsync(text, language, disabledRules, token);
        }
        catch (HttpRequestException ex)
        {
            Log.Warn($"Grammar check failed: {ex.Message}");
            if (_server == null || _server.HasExited)
            {
                LastError = "The LanguageTool server stopped";
                StopCore();
                StateChanged?.Invoke();
            }
            return [];
        }
    }

    public void Stop()
    {
        _startCancellation?.Cancel();
        StopCore();
        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        _startCancellation?.Cancel();
        StopCore();
    }

    // The first check of each language loads its rules (several seconds), so do it up front.
    private static async Task WarmUpAsync(LanguageToolClient client, IReadOnlyCollection<string> languages, CancellationToken token)
    {
        foreach (var language in languages)
        {
            try
            {
                await client.CheckAsync("Test.", language, [], token);
            }
            catch (HttpRequestException ex)
            {
                Log.Warn($"LanguageTool warm-up for '{language}' failed: {ex.Message}");
            }
        }
    }

    private void StopCore()
    {
        IsReady = false;
        _client?.Dispose();
        _client = null;
        _server?.Dispose();
        _server = null;
    }
}
