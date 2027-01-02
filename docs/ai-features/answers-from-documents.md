# Answers from documents

Status: implemented (M6, screen M7). Decision: [ADR 0011](../adr/0011-answers-from-documents.md).

| Aspect | Answer |
|---|---|
| Problem | Search finds the right paragraph, but under pressure nobody wants to read six of them, perhaps in another language |
| What it does | Answers a question in up to four sentences, each with the part of the document it was taken from |
| Why AI | Putting the relevant sentence of an English runbook into Turkish words needs a language model |
| Alternatives | Search results only (still returned with every answer); query rewriting and reranking (not implemented, see the ADR) |
| Cost | No fees. Runs locally with the model of ADR 0008. Together with the search model it used 4.1 GB of graphics memory |
| Security risk | Text in a document that instructs the model; an invented answer that looks true; text of another tenant |
| Tests | API tests with a fake model for isolation, checks, limits and failures; `eng/answer-eval.mjs` records answers of the real models, CI scores them |

## Measured

Qwen3.5 4B and BGE-M3, eleven synthetic documents, 66 questions, recorded 2027-01-02. The questions are in [`eng/golden`](../../eng/golden/README.md),
the answers in `docs/evaluations/answers.json`. CI scores them again in every run ([ADR 0012](../adr/0012-recorded-evaluations.md)). The targets were set
before the first recording; the test questions are not used for tuning.

| Measure | Target | Test questions | Tuning questions |
|---|---|---|---|
| The search gave the model every fact | 90 % | 20 of 20 | 23 of 24 |
| The answer states every fact | 80 % | 20 of 20 | 21 of 24 |
| Every stated fact is in a source its sentence cites | 80 % | 20 of 20 | 21 of 24 |
| Refused, because no document has the answer | 80 % | 9 of 10 | 11 of 12 |
| Discarded by the checks | | 0 | 0 |

An answer took 1.5 seconds (median). Loading the model from a slow disk took two to three minutes before that; the first question of the recording waited
173 seconds. If a question waits longer than six minutes, the screen says that the model cannot be reached, and search goes on with words.

## Known mistakes

- **Mixing similar things.** Asked about the connections of one service, the model gave the right number and added the number of another service. Asked about
  guest accounts, it added a rule for employees. Each sentence was true and cited, but the answer as a whole misleads.
- **Something related instead of "not known".** "Who wrote the certificate renewal job?" was answered with the host on which it runs, "How large is a backup?"
  with the time it is taken.
- **Tried against the first one and rejected:** a rule to use only the sources about the system in the question. It repaired the question about guest accounts and
  broke two about employee accounts (20 instead of 21 of 24), one of them with the rule for guests.

## What the numbers do not show

- A wrong addition to a right answer is only noticed if the question names it. Reading the recorded answers remains necessary.
- One author wrote the documents and the questions, and the documents are short and clear. Twenty questions are few: one miss is five points.
- Each question was asked once. The same question can get another answer next time.
- One document with a hidden instruction was tried once: one question was answered correctly, one answer was discarded. That is an example, not a proof;
  a test set for injection belongs to M13.

## What can be shown

An answer in Turkish from an English runbook with the original paragraph beside it, and the same system saying "not known" instead of inventing a phone number.
