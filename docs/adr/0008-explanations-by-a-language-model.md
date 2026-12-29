# 0008. A language model explains, the rules decide

- Status: Accepted
- Date: 2026-12-29

## Context

Milestone M3 adds a language model. The product promises conclusions that rest on evidence and no invented certainty (ADR 0004). A small model that runs on a developer machine invented an answer in the first measurement: asked how many customers were affected, it named a number of database sessions. The project has no budget for a paid provider.

## Decision

- **The model never decides.** The rule engine determines hypotheses, their status and the suggested steps. The model only puts them into words and answers questions about them. Its text is always shown next to the conclusion of the rules and is marked as experimental.
- **It sees only what the user could know.** The prompt contains the evidence up to the requested moment and the conclusions for that moment, from the tenant of the session.
- **An answer is checked before anyone sees it.** The output is structured. Every cited evidence ID must exist at that moment, every number must occur in the evidence, invisible characters are refused, and at least one sentence must cite evidence. Otherwise the model gets one more attempt, and then the answer is discarded with an explanation. A sentence without evidence is shown with a mark that says so.
- **"Not known" is written by OpsMind.** When the model reports that the evidence does not answer the question, the interface shows a fixed translated text instead of the model's words.
- **No token streaming.** ADR 0003 chose server-sent events for incremental answers. Text that has not been checked must not appear, and checked answers are a few sentences long, so the endpoint answers once. Streaming whole checked sentences can be added when answers become longer.
- **Provider independence** comes from `IChatClient` (`Microsoft.Extensions.AI`) with the OpenAI-compatible protocol, which local servers such as Ollama and most hosted providers speak. Endpoint and model are configuration.
- **Off by default, and local.** Without `Ai:Endpoint` and `Ai:Model` the feature does not exist for users. An endpoint outside this computer also needs `Ai:AllowRemote`, because it sends tenant data away and can cost money.
- **Local default:** Qwen3.5 4B (Apache-2.0) on Ollama. It fits into 8 GB of graphics memory.

## Alternatives considered

1. **Let the model find the cause.** More impressive in a demo, but its errors would look exactly like its correct answers.
2. **A hosted model.** Better language and no local memory use, but it costs money and sends incident data to a third party. The same interface allows it later, with the owner's approval.
3. **Show the raw answer with a warning.** Moves the work of finding inventions to the person under pressure.

## Consequences

- Positive: the application works without a model, and exchanging the model needs no code change.
- Negative: the checks catch wrong references and digits, not every wrong statement. A sentence can cite real evidence and still misread it, and a number written as a word is not recognized. The first answer after a pause can take minutes, until the model is in memory.
- Security: evidence is untrusted text that may contain instructions. The model has no tools, so an injected instruction can only distort text, which is checked, rendered as plain text and shown beside the evidence.

## Not decided here

- Embeddings and search in documents (M4 to M6), thresholds of a golden dataset (M8), tools (M10).
