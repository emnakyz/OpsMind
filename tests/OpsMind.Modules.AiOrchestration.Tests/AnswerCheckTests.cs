namespace OpsMind.Modules.AiOrchestration.Tests;

public sealed class AnswerCheckTests
{
    private const string Given = "E01 14:00 release 5.8.0\nE02 14:08 latency 1,9 sn, 271 of 300 sessions";

    private static readonly Dictionary<string, string> _evidence = new() { ["E01"] = "INC-1-E01", ["E02"] = "INC-1-E02" };

    [Fact]
    public void Checked_answer_carries_the_full_evidence_ids()
    {
        var explanation = Read("""{"answerable":true,"sentences":[{"text":" 271 of 300 sessions wait. ","evidence":["E02","E02"]},{"text":"The rest is open.","evidence":[]}]}""");

        Assert.Equal(ExplanationOutcome.Answered, explanation!.Outcome);
        Assert.Equal("271 of 300 sessions wait.", explanation.Sentences[0].Text);
        Assert.Equal(["INC-1-E02"], explanation.Sentences[0].EvidenceIds);
        Assert.Empty(explanation.Sentences[1].EvidenceIds);
    }

    [Theory]
    [InlineData("""{"answerable":true,"sentences":[{"text":"It broke.","evidence":["E03"]}]}""")] // cites evidence that is not known yet
    [InlineData("""{"answerable":true,"sentences":[{"text":"E03 shows it.","evidence":["E01"]}]}""")] // the same inside the text
    [InlineData("""{"answerable":true,"sentences":[{"text":"4812 customers were affected.","evidence":["E02"]}]}""")] // invented number
    [InlineData("""{"answerable":true,"sentences":[{"text":"Latency was 1,8 sn.","evidence":["E02"]}]}""")] // changed number
    [InlineData("""{"answerable":true,"sentences":[{"text":"Latency was 1.9 sn.","evidence":["E02"]}]}""")] // evidence and answer have one language
    [InlineData("""{"answerable":true,"sentences":[{"text":"271 300 sessions wait.","evidence":["E02"]}]}""")] // both numbers occur, but apart
    [InlineData("""{"answerable":true,"sentences":[{"text":"Latency was 9 sn.","evidence":["E02"]}]}""")] // part of a number
    [InlineData("""{"answerable":true,"sentences":[{"text":"The database is broken.","evidence":[]}]}""")] // no evidence at all
    [InlineData("""{"answerable":true,"sentences":[{"text":"Shown as \u202e271 sessions.","evidence":["E02"]}]}""")] // reversed on the screen
    [InlineData("""{"answerable":true,"sentences":[{"text":"Hidden\u200b text.","evidence":["E02"]}]}""")]
    [InlineData("""{"answerable":true,"sentences":[{"text":"½ of all requests failed.","evidence":["E02"]}]}""")]
    [InlineData("""{"answerable":true,"sentences":[null]}""")]
    [InlineData("""{"answerable":true,"sentences":[{"text":"It broke.","evidence":["E01",null]}]}""")]
    [InlineData("[]")]
    [InlineData("""{"answerable":true,"sentences":[]}""")]
    [InlineData("""{"answerable":true,"sentences":[{"text":" ","evidence":["E01"]}]}""")]
    [InlineData("""{"answerable":true,"sentences":[{"text":null,"evidence":["E01"]}]}""")]
    [InlineData("""{"answerable":true}""")]
    [InlineData("null")]
    [InlineData("The deployment did it.")]
    [InlineData("")]
    public void Answer_that_is_not_covered_by_the_evidence_is_refused(string answer) => Assert.Null(Read(answer));

    [Fact]
    public void Not_known_never_repeats_the_words_of_the_model()
    {
        var explanation = Read("""{"answerable":false,"sentences":[{"text":"Probably 5000 customers.","evidence":[]}]}""");

        Assert.Equal(ExplanationOutcome.NotKnown, explanation!.Outcome);
        Assert.Empty(explanation.Sentences);
    }

    [Fact]
    public void Too_long_an_answer_is_refused()
    {
        var sentence = """{"text":"Release 5.8.0 went out.","evidence":["E01"]}""";

        Assert.Null(Read($$"""{"answerable":true,"sentences":[{{string.Join(',', Enumerable.Repeat(sentence, 5))}}]}"""));
        Assert.Null(Read($$"""{"answerable":true,"sentences":[{"text":"{{new string('a', 601)}}","evidence":["E01"]}]}"""));
    }

    private static Explanation? Read(string answer) => AnswerCheck.Read(answer, _evidence, Given);
}
