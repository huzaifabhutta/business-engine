using System.Collections.Concurrent;
using App.Desk.Connection;

namespace App.Desk.Tests;

internal sealed class MemoryStore : IDeskStore
{
    private readonly ConcurrentDictionary<string, string> _texts = [];

    public string? Read(string name) => _texts.GetValueOrDefault(name);

    public void Write(string name, string text) => _texts[name] = text;
}
