namespace OpsMind.Modules.Incidents;

/// <summary>The table of ADR 0013.</summary>
internal static class PriorityRule
{
    public static Priority? Of(RequestCategory? category, AffectedPeople? affected, AbilityToWork? work)
    {
        Priority? priority = (affected, work) switch
        {
            (null, _) or (_, null) => null,
            (AffectedPeople.Many, AbilityToWork.Stopped) => Priority.P1,
            (AffectedPeople.Many, AbilityToWork.Hindered) or (AffectedPeople.Several, AbilityToWork.Stopped) => Priority.P2,
            (AffectedPeople.Many, _) or (AffectedPeople.Several, AbilityToWork.Hindered) or (AffectedPeople.One, AbilityToWork.Stopped) => Priority.P3,
            _ => Priority.P4,
        };

        // A stolen laptop affects one person who can still work, and cannot wait.
        return category == RequestCategory.Security && priority != Priority.P1 ? Priority.P2 : priority;
    }
}
