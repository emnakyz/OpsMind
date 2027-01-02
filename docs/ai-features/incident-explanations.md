# Explanations of an incident

Status: implemented as experimental (M3). Decision: [ADR 0008](../adr/0008-explanations-by-a-language-model.md).

| Aspect | Answer |
|---|---|
| Problem | The rules name a cause and its evidence, but a person joining an incident wants to ask "why not the payment gateway?" in their own words |
| What it does | Puts the conclusion of the rules into words and answers questions about one moment, each statement with its evidence |
| Why AI | Free questions in two languages cannot be answered with prepared texts |
| Alternatives | The rule engine alone (always shown beside the answer, and the default); letting the model find the cause (rejected, see the ADR) |
| Cost | No fees. Runs locally with Qwen3.5 4B, a 3.3 GB download |
| Security risk | An invented cause that looks true; text in a log line that instructs the model; incident data sent to a remote model |
| Tests | Unit tests of the checks, API tests with a fake model; `eng/ai-eval.mjs` for quality with the real model |

## Measured

2026-12-29, `eng/ai-eval.mjs`, one synthetic incident: 11 of 12 answerable questions were answered with fitting evidence, and 7 of 8 questions without
an answer in the evidence were refused.

## What the numbers do not show

- The instructions were tuned on the same 20 questions, so expect less on others.
- The questions are not part of the golden set of [ADR 0012](../adr/0012-recorded-evaluations.md) and are not scored in CI.
- The checks find invented references and digits. A sentence can cite real evidence and still misread it.

## What can be shown

A question about the cause at 14:08 that is answered with "not known", and at 14:22 with its evidence.
