namespace OpsMind.Modules.Incidents.Tests;

public sealed class PriorityRuleTests
{
    [Theory]
    [InlineData(AffectedPeople.Many, AbilityToWork.Stopped, Priority.P1)]
    [InlineData(AffectedPeople.Many, AbilityToWork.Hindered, Priority.P2)]
    [InlineData(AffectedPeople.Many, AbilityToWork.Works, Priority.P3)]
    [InlineData(AffectedPeople.Several, AbilityToWork.Stopped, Priority.P2)]
    [InlineData(AffectedPeople.Several, AbilityToWork.Hindered, Priority.P3)]
    [InlineData(AffectedPeople.Several, AbilityToWork.Works, Priority.P4)]
    [InlineData(AffectedPeople.One, AbilityToWork.Stopped, Priority.P3)]
    [InlineData(AffectedPeople.One, AbilityToWork.Hindered, Priority.P4)]
    [InlineData(AffectedPeople.One, AbilityToWork.Works, Priority.P4)]
    [InlineData(null, AbilityToWork.Stopped, null)]
    [InlineData(AffectedPeople.Many, null, null)]
    [InlineData(null, null, null)]
    public void Priority_follows_the_table_and_security_is_at_least_P2(AffectedPeople? affected, AbilityToWork? work, Priority? expected)
    {
        Assert.Equal(expected, new Triage(RequestCategory.Network, affected, work).Priority);
        Assert.Equal(expected, new Triage(null, affected, work).Priority);
        Assert.Equal(expected == Priority.P1 ? Priority.P1 : Priority.P2, new Triage(RequestCategory.Security, affected, work).Priority);
    }
}
