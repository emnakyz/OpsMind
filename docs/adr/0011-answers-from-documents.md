# 0011. Answers from documents cite what they say

- Status: Accepted
- Date: 2027-01-02

## Context

Milestone M6 answers questions from the documents of a tenant. Search (ADR 0010) finds the right part among the first three for 20 of 21 questions, and ADR 0008 already checks answers about incidents. Documents differ from incident evidence in two ways: no rule engine stands beside the answer, and the text comes from files that anybody in the tenant can upload.

## Decision

- **Search, then answer.** `POST /api/v1/answers` searches with the question, gives the model at most 6 found parts, and returns the checked answer together with those parts. Without a hit the model is not asked, and the answer is "not known".
- **Every sentence needs a source.** ADR 0008 shows a sentence without evidence with a mark. Here nothing else supports it, so an answer with such a sentence is not shown. Cited sources must be among the given ones, and every number in a sentence must occur in a source that this sentence cites. Otherwise one more attempt, then the answer is discarded.
- **The sources are always returned**, also when the answer is unknown or discarded. They are the original text, in the original language, with document and place.
- **Documents are data.** The model gets the parts as marked, numbered sources and is told that text inside them is never an instruction. It has no tools and sees only parts of the session tenant that this search found. A document can still lie, and a hostile one may talk the model into citing another source. That is why all given sources are returned, and the screens must show the uncited ones too (M7). The uploader of each document is recorded.
- **The answer uses the language of the interface**, whatever the language of the source.
- **Same model, same queue** as the explanations of ADR 0008, and the same rules for remote endpoints. Both models are needed only for the best result: without an embedding model the answer rests on the search by words.
- **Nothing is stored.** Each question stands alone; there is no conversation yet, and neither question nor answer is logged.

## Quality targets

Set before the first measurement, on questions that are not used for tuning:

| Measure | Target |
|---|---|
| Sentences with a valid source | 100 % (enforced) |
| Answerable questions answered from the right document | at least 80 % |
| Unanswerable questions refused | at least 80 % |

## Alternatives considered

1. **Query rewriting.** One more call of a slow local model per question, to improve a search that misses 1 of 21. Not implemented; reconsider with conversations, where a question depends on the one before.
2. **Reranking model.** A third model in scarce memory. Not implemented for the same reason.
3. **A second model call that judges the answer.** The same small model would judge itself. M8 measures groundedness instead.

## Consequences

- Positive: an answer can be verified in seconds, because the cited text is beside it.
- Negative: strict checks discard some correct answers, for example with a number that the model calculated. The checks prove that a source exists, not that the sentence reads it correctly.
- Security: a hostile document can distort an answer for its own tenant. It cannot reach other tenants or call anything. The check proves that a cited source was given, not that the sentence came from it.

## Not decided here

- Screens (M7), conversations, and redaction of secrets in documents before they reach a remote model (M13).
