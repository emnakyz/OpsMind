using System.Reflection;
using System.Text.Json;

namespace OpsMind.BuildingBlocks;

/// <summary>The texts an assembly shows to users, in one language, by stable key. Each supported language has one embedded file, <c>Texts/{code}.json</c>.</summary>
public sealed class Texts
{
    private static readonly JsonSerializerOptions _jsonOptions = new() { AllowDuplicateProperties = false };

    private readonly IReadOnlyDictionary<string, string> _entries;

    /// <exception cref="InvalidOperationException">A required text is missing or blank, or a text is not used.</exception>
    public Texts(Language language, IReadOnlyDictionary<string, string> entries, IReadOnlySet<string> requiredKeys)
    {
        var missing = requiredKeys.Where(key => string.IsNullOrWhiteSpace(entries.GetValueOrDefault(key))).ToList();
        var unused = entries.Keys.Where(key => !requiredKeys.Contains(key)).ToList();

        if (missing.Count > 0 || unused.Count > 0)
        {
            throw new InvalidOperationException(
                $"The texts for '{language}' do not match the keys in use. Missing: [{string.Join(", ", missing)}]. Unused: [{string.Join(", ", unused)}].");
        }

        _entries = entries;
    }

    public string this[string key] => _entries[key];

    /// <summary>Loads every supported language. Call it at startup, so that an incomplete file stops the process instead of showing a blank.</summary>
    public static IReadOnlyDictionary<Language, Texts> LoadAll(Assembly assembly, IReadOnlySet<string> requiredKeys) =>
        Language.Supported.ToDictionary(language => language, language => new Texts(language, ReadEntries(assembly, language), requiredKeys));

    private static Dictionary<string, string> ReadEntries(Assembly assembly, Language language)
    {
        var name = $"Texts/{language}.json";
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The embedded resource {name} is missing in {assembly.GetName().Name}.");

        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream, _jsonOptions)
            ?? throw new InvalidOperationException($"The embedded resource {name} in {assembly.GetName().Name} is empty.");
    }
}
