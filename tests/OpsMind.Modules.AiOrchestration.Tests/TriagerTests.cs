namespace OpsMind.Modules.AiOrchestration.Tests;

public sealed class TriagerTests
{
    private const string Title = "VPN bağlanmıyor";
    private const string Description = "Evden çalışıyorum,\n  sabahtan beri hiçbir işimi yapamıyorum.";

    [Fact]
    public void Choice_carries_the_words_of_the_request()
    {
        var proposal = Read("Evden çalışıyorum", "One", "\"SABAHTAN beri hiçbir işimi yapamıyorum.\"", "Stopped", "vpn", "Network");

        Assert.Equal(new Finding<TriageCategory>(TriageCategory.Network, "VPN"), proposal!.Category);
        Assert.Equal(new Finding<TriageAffected>(TriageAffected.One, "Evden çalışıyorum"), proposal.Affected);
        Assert.Equal(new Finding<TriageWork>(TriageWork.Stopped, "sabahtan beri hiçbir işimi yapamıyorum"), proposal.Work);
    }

    [Theory]
    [InlineData("the whole company", "Many")] // not in the request
    [InlineData("", "One")]
    [InlineData("\"..\"", "One")]
    [InlineData("VPN", "NotStated")]
    [InlineData("VPN", "Everybody")]
    [InlineData("VPN", "0")]
    [InlineData("VPN", "one")]
    [InlineData("bağlanmıyor Evden", "One")] // across title and description
    public void Choice_without_words_of_the_request_is_not_stated(string quote, string affected)
    {
        var proposal = Read(quote, affected, "VPN", "Stopped", "VPN", "Network");

        Assert.Null(proposal!.Affected);
        Assert.NotNull(proposal.Work);
        Assert.NotNull(proposal.Category);
    }

    [Fact]
    public async Task Quote_that_is_not_in_the_request_gets_one_more_attempt()
    {
        using var better = new RecordingModel(Answer("the whole company", "Many", "VPN", "Stopped", "VPN", "Network"), Answer("Evden çalışıyorum", "One", "VPN", "Stopped", "VPN", "Network"));
        using var same = new RecordingModel(Answer("the whole company", "Many", "VPN", "Stopped", "VPN", "Network"), Answer("everybody", "Many", "VPN", "Stopped", "VPN", "Network"));

        using var broken = new RecordingModel(Answer("the whole company", "Many", "VPN", "Stopped", "VPN", "Network"), "no JSON");

        Assert.Equal(TriageWork.Stopped, (await ProposeAsync(broken))!.Work!.Value);
        Assert.Equal(TriageAffected.One, (await ProposeAsync(better))!.Affected!.Value);
        var partly = await ProposeAsync(same);
        Assert.Null(partly!.Affected);
        Assert.Equal(TriageCategory.Network, partly.Category!.Value);

        static Task<TriageProposal?> ProposeAsync(RecordingModel model) =>
            new Triager(new ModelQueue(model)).ProposeAsync(Title, Description, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("one", "Lost company phone", null)]
    [InlineData("many", "Our office in Germany", null)]
    [InlineData("one", "The phone of one colleague", "one")]
    [InlineData("phone one", "my phone one", "phone one")]
    [InlineData("ps aux grep api", "Run ps aux | grep api now", "ps aux | grep api")]
    [InlineData("a+b (c)", "x a+b (c) y", "a+b (c)")]
    [InlineData("\u00a0\u00a0\u00a0", "a b", null)]
    [InlineData("| it is | down |", "it\n  is\tdown", "it is down")]
    public void Quote_is_found_as_whole_words_and_shown_as_written(string quote, string text, string? expected) =>
        Assert.Equal(expected, AnswerCheck.FindQuote(quote, 3, [text]));

    [Fact]
    public void Quote_can_go_over_the_end_of_a_line() =>
        Assert.Equal("çalışıyorum, sabahtan", Read("çalışıyorum, sabahtan", "One", "", "NotStated", "", "Other")!.Affected!.Quote);

    [Theory]
    [InlineData("not even JSON")]
    [InlineData("null")]
    [InlineData("""{"affected":"One"}""")]
    [InlineData("""{"affectedQuote":null,"affected":"One","workQuote":"","work":"Works","categoryQuote":"","category":"Other"}""")]
    public void Answer_in_another_form_is_refused(string answer) => Assert.Null(Triager.Read(answer, Title, Description).Proposal);

    private static TriageProposal? Read(string affectedQuote, string affected, string workQuote, string work, string categoryQuote, string category) =>
        Triager.Read(Answer(affectedQuote, affected, workQuote, work, categoryQuote, category), Title, Description).Proposal;

    private static string Answer(string affectedQuote, string affected, string workQuote, string work, string categoryQuote, string category) =>
        System.Text.Json.JsonSerializer.Serialize(new { affectedQuote, affected, workQuote, work, categoryQuote, category });
}
