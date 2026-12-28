namespace OpsMind.BuildingBlocks;

/// <summary>A language OpsMind can answer in. Only the instances in <see cref="Supported"/> exist, so raw input never becomes a language.</summary>
public sealed class Language
{
    public static readonly Language Turkish = new("tr");
    public static readonly Language English = new("en");

    /// <summary>The single list of supported languages.</summary>
    public static readonly IReadOnlyList<Language> Supported = [Turkish, English];

    public static readonly Language Default = Turkish;

    private Language(string code) => Code = code;

    /// <summary>The primary language subtag, for example <c>tr</c>.</summary>
    public string Code { get; }

    /// <summary>The supported language of a tag such as <c>en</c> or <c>en-US</c>, or <see cref="Default"/> when there is none.</summary>
    public static Language Resolve(string? tag)
    {
        var primarySubtag = tag?.Split('-')[0];

        return Supported.FirstOrDefault(language => string.Equals(language.Code, primarySubtag, StringComparison.OrdinalIgnoreCase)) ?? Default;
    }

    public override string ToString() => Code;
}
