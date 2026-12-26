using PersonalTools.PEAnalyzer.Models;
using System.Collections.Concurrent;
using System.IO;

namespace PersonalTools.UserControls;

// One cache per root. Only the completed PE data is shared (read-only after parsing);
// resolving children and checking ancestors always belong to the requesting branch.
internal sealed class DependencySnapshots(Func<string, PEInfo?> parse)
{
    private readonly ConcurrentDictionary<string, Lazy<PEInfo?>> entries = new(StringComparer.OrdinalIgnoreCase);

    internal void Clear() => entries.Clear();
    internal PEInfo? Get(string path) => GetSnapshot(Path.GetFullPath(path));
    private PEInfo? GetSnapshot(string path)
    {
        using var lookup = LookupPath(path);
        return lookup.Value;
    }

    private Lookup LookupPath(string path) => new(this, path, entries.GetOrAdd(path, Create));
    private Lazy<PEInfo?> Create(string path) => new(() => parse(path));

    // A late waiter must not remove a newer retry. A throwing Lazy has no created value.
    private readonly struct Lookup(DependencySnapshots owner, string path, Lazy<PEInfo?> pending) : IDisposable
    {
        public PEInfo? Value => pending.Value;
        private bool Succeeded => pending.IsValueCreated && Value is not null;

        public void Dispose()
        {
            if (!Succeeded) owner.RemoveFailed(path, pending);
        }
    }

    private void RemoveFailed(string path, Lazy<PEInfo?> pending)
        => entries.TryRemove(new KeyValuePair<string, Lazy<PEInfo?>>(path, pending));
}
