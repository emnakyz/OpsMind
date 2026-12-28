using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Incidents.Tests;

public sealed class IncidentLanguageTests
{
    private static readonly HashSet<string> _textProperties =
        ["Title", "Message", "RecordedCause", "MissingEvidence", "Label", "Description", "HypothesisTitle"];

    private static readonly TenantId[] _tenants =
    [
        new(Guid.Parse("6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10")),
        new(Guid.Parse("b2d94c1e-3a68-4f57-8e21-90c7d5a3f682")),
    ];

    private readonly DemoIncidentQueries _queries = new();

    // Every answer the module can give: each incident of each tenant at every moment something happened.
    [Fact]
    public void Languages_differ_only_in_text()
    {
        var (turkishFacts, turkishTexts) = Split(EverythingIn(Language.Turkish));
        var (englishFacts, englishTexts) = Split(EverythingIn(Language.English));

        Assert.Equal(englishFacts, turkishFacts);
        Assert.Equal(englishTexts.Count, turkishTexts.Count);
        Assert.All(englishTexts.Zip(turkishTexts), pair => Assert.NotEqual(pair.First, pair.Second));
    }

    [Fact]
    public void Texts_are_in_the_requested_language()
    {
        var asOf = new DateTimeOffset(2026, 11, 17, 14, 40, 0, TimeSpan.Zero);
        var turkish = _queries.GetReplay(_tenants[0], "INC-2041", Language.Turkish)!.Events[3];
        var shared = _queries.GetAnalysis(_tenants[0], "INC-2041", asOf, Language.Turkish)!.SimilarIncidents[^1].SharedSignals[0];

        Assert.Equal(("nöbetçi mühendis", "Gecikme alarmını üstlendi ve incelemeye başladı."), (turkish.Source, turkish.Message));
        Assert.Equal(("latency-high", "Yüksek gecikme"), (shared.Signal, shared.Label));
        Assert.Equal("on-call engineer", _queries.GetReplay(_tenants[0], "INC-2041", Language.English)!.Events[3].Source);
    }

    [Fact]
    public void Every_language_has_exactly_the_texts_in_use()
    {
        // Loading compares the shipped files with the keys in use, in both directions.
        var texts = IncidentTexts.Load(DemoIncidentQueries.LoadIncidents());

        Assert.Equal(Language.Supported, texts.Keys);

        // Registered as an instance, so that the same check stops the start of the host and not the first request.
        Assert.NotNull(Assert.Single(new ServiceCollection().AddIncidentsModule()).ImplementationInstance);
    }

    [Fact]
    public void Missing_blank_and_unused_texts_are_rejected_by_name()
    {
        var keys = new HashSet<string> { "a", "b" };

        AssertRejected("Missing: [b]", new() { ["a"] = "A" });
        AssertRejected("Missing: [b]", new() { ["a"] = "A", ["b"] = " " });
        AssertRejected("Unused: [c]", new() { ["a"] = "A", ["b"] = "B", ["c"] = "C" });
        Assert.Equal("B", new Texts(Language.English, new Dictionary<string, string> { ["a"] = "A", ["b"] = "B" }, keys)["b"]);

        void AssertRejected(string reason, Dictionary<string, string> entries) =>
            Assert.Contains(reason, Assert.Throws<InvalidOperationException>(() => new Texts(Language.English, entries, keys)).Message, StringComparison.Ordinal);
    }

    private JsonNode EverythingIn(Language language) => JsonSerializer.SerializeToNode(
        _tenants.SelectMany(tenant => _queries.ListIncidents(tenant, language).Select(incident =>
        {
            var replay = _queries.GetReplay(tenant, incident.Id, language)!;
            var moments = replay.Events.Select(e => e.TimestampUtc).Prepend(incident.StartedAtUtc.AddMinutes(-1));

            return new
            {
                Incident = incident,
                Replay = replay,
                TurningPoints = _queries.GetTurningPoints(tenant, incident.Id, language),
                Analyses = moments.Select(moment => _queries.GetAnalysis(tenant, incident.Id, moment, language)).ToList(),
            };
        })))!;

    /// <summary>Replaces every text by a placeholder, so that what remains must not depend on the language.</summary>
    private static (string Facts, List<string> Texts) Split(JsonNode root)
    {
        var texts = new List<string>();
        Visit(root, isText: false);

        return (root.ToJsonString(), texts);

        void Visit(JsonNode? node, bool isText)
        {
            if (node is JsonObject item)
            {
                // A person's role is translated; the name of a system is not.
                var byPerson = (string?)item["Kind"] is "HumanAction" or "Resolution";

                foreach (var (name, value) in item.ToList())
                {
                    Visit(value, _textProperties.Contains(name) || (byPerson && name == "Source"));
                }
            }
            else if (node is JsonArray list)
            {
                foreach (var value in list.ToList())
                {
                    Visit(value, isText);
                }
            }
            else if (isText)
            {
                texts.Add((string)node!);
                node!.ReplaceWith("text");
            }
        }
    }
}
