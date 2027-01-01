using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace CloudriseReborn;

/// <summary>
/// A value the whole server uses. The self-test runs many servers at once in one process, and each group of it changes such values for its own checks.
/// So a group has its own ones there, and nobody else notices. A running server never has groups.
/// </summary>
sealed class Setting<T>(T usual)
{
    T _usual = usual;
    readonly ConcurrentDictionary<object, StrongBox<T>> _own = [];

    public T Now
    {
        get => Group.Mine is { } group && _own.TryGetValue(group, out var own) ? own.Value! : _usual;
        set { if (Group.Mine is { } group) _own[group] = new(value); else _usual = value; }
    }
}

/// <summary>What belongs together in the self-test: everything started from the place that called <see cref="Begin"/>, also what goes on later.</summary>
static class Group
{
    static readonly AsyncLocal<object?> Current = new();
    static volatile bool _any;

    internal static object? Mine => _any ? Current.Value : null;
    internal static void Begin() { _any = true; Current.Value = new(); }
}
