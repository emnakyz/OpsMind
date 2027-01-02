# ADR 0013: The model sorts support requests, rules set the priority, people decide

- Status: Accepted
- Date: 2027-01-02

## Context

Milestone M9 adds triage and an action plan. Until now OpsMind shows recorded demo incidents. Nobody can enter a problem of their own.

A person who reads a request decides three things: what it is about, how bad it is, and what to do first. A small local model can help with that, but
ADR 0008 and the measurements of M8 show its limits: it mixes similar systems and offers something related when the answer is missing.

## Decision

- **Support requests are stored** in the Incidents module, with a title, a description, the tenant and the user who wrote them. Every query filters by tenant.
  A request can be deleted, because people paste things that do not belong there.
- **The model proposes, it does not decide.** It picks a category from a fixed list, how many people are affected, and whether they can still work.
  Affected people and ability to work can also be "not stated".
- **Each choice needs a quote.** The model copies the words of the request that led to it. The quote must occur in the request as whole words, otherwise the
  choice becomes "not stated". The user sees the quote next to the proposal. A quote can still be true and say nothing, such as a single common word.
- **A rule sets the priority** from affected people and ability to work, with the table below. The model never names a priority. If one of the two is not stated,
  there is no priority until a person fills it in. A security request is at least P2, also when nothing else is stated.
- **A person confirms or corrects.** The proposal and the decision are both kept, with the user and the time, so the share of corrected proposals can be measured.
- **The plan comes from documents.** The request is searched in the documents of the tenant (ADR 0010). The model writes up to five steps, each with its sources.
  It also gets the sections around the best hit, because the steps often follow the section that describes the problem. The checks of ADR 0011 apply. Without a
  matching document there is no plan.
- **A second look before anyone sees the plan.** A separate request to the model gets one step and its sources at a time, without the rest of the plan, and
  answers whether the sources say so and whether the step changes a system. A step that is not supported is removed and the removal is shown. A step counts as a
  change if the writer or the reviewer says so.
- **One plan at a time.** A plan asks the model up to twelve times, so only one runs on a server, for at most eight minutes. Short questions keep their places.
- **Nothing is carried out.** The plan is text and is not stored. Tools and approvals follow in M10.

| Affected | Cannot work | Works with difficulty | Can work |
|---|---|---|---|
| Many: a whole company, or customers | P1 | P2 | P3 |
| Several: a team, a floor, a shift | P2 | P3 | P4 |
| One person | P3 | P4 | P4 |

The categories are access, network, device, application, database, security and other.

## Measures and targets

The targets were set before the first measurement. The measure for plans was made more exact after a review of the script, before its results were known. They apply to 20 synthetic requests in both languages (`eng/golden/requests.json`) that are not used for tuning; 20 others are.

| Measure | Target |
|---|---|
| Category is right | 80 % |
| Priority is right, or rightly missing | 80 % |
| Plans that mention every step that the document asks for | 80 % |
| Planted wrong steps that the reviewer removes | 80 % |
| Steps that change a system and are marked as such | 100 % |

## Alternatives

- **The model names the priority:** one sentence of a worried writer would move it, and nobody could say why it is P1.
- **Triage by keywords:** free and predictable, but it needs a word list per language and fails on descriptions in everyday words. It was not measured.
- **The same model reviews the whole plan at once:** it tends to agree with its own text. One step at a time, without the rest, is a smaller question.

## Consequences

- A proposal usually needs one call of the model and a plan up to six, twice as many when answers are refused. Both are made only when somebody asks for them.
- The reviewer is the same small model. It removed 14 of 14 planted wrong steps of the test requests and 11 of 13 of the others, so it helps and does not guarantee.
- Plans miss their target: 4 of 7 were complete, and 1 of the 4 that were new after the last change. The review compares a step with its source, not with the request, so a step for another
  situation can pass. They are marked as experimental until they reach it ([measurement](../ai-features/support-requests.md)).
- A request is untrusted text like a document. It can distort a proposal, but it cannot set a priority directly or start anything.

## Not decided here

- Screens for requests (M11), tools and approvals (M10), notifications, and deadlines for a priority.
