namespace JSdotNet.AppDefaults.C4;

/// <summary>A command line of <c>--name value</c> options and bare flags, checked against what a level accepts.</summary>
internal sealed class Arguments
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);

    private Arguments() { }

    /// <summary>Parses <paramref name="args"/>; throws <see cref="ArgumentException"/> on anything not accepted.</summary>
    public static Arguments Parse(IReadOnlyList<string> args, IReadOnlyCollection<string> options, IReadOnlyCollection<string> flags)
    {
        var parsed = new Arguments();
        for (var i = 0; i < args.Count; i++)
        {
            var name = args[i];
            if (flags.Contains(name))
            {
                parsed._flags.Add(name);
            }
            else if (options.Contains(name))
            {
                if (i + 1 >= args.Count) throw new ArgumentException($"{name} needs a value");
                parsed._values[name] = args[++i];
            }
            else
            {
                throw new ArgumentException($"unknown argument: {name}");
            }
        }

        return parsed;
    }

    public string? Value(string name) => _values.GetValueOrDefault(name);

    public bool Has(string flag) => _flags.Contains(flag);

    /// <summary>The repository root: <c>--root</c>, else the current directory.</summary>
    public string Root(string currentDirectory) => Path.GetFullPath(Value("--root") ?? currentDirectory, currentDirectory);
}
