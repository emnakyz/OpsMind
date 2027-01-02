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
| Tests | API tests with a fake model for isolation, checks, limits and failures; `eng/answer-eval.mjs` for quality with the real models |

## Measured

2027-01-02, `eng/answer-eval.mjs`, Qwen3.5 4B and BGE-M3, five synthetic documents. The targets were set before, and the held-out questions were not used for the instructions.

| Measure | Target | Tuning questions | Held-out questions |
|---|---|---|---|
| Answered from the right document | at least 80 % | 12 of 12 | 13 of 13 |
| Refused, because no document has the answer | at least 80 % | 6 of 6 | 7 of 8 |
| Discarded by the checks | | 0 | 0 |
| Sentences with a valid source | 100 % | 100 % | 100 % |

An answer took 1.6 seconds (median). Before that the model was loaded from a slow disk, which took about three minutes. On a busy machine it took longer than the six minutes a question waits; the screen then says that the model cannot be reached, and search goes on with words.

The questions are in `eng/answer-questions.json` and `eng/answer-questions-heldout.json`. Once the held-out ones are used for tuning, they need successors.

## What the numbers do not show

- The one miss: "Who wrote the certificate renewal job?" was answered with the host on which the job runs. True and cited, but not what was asked.
- "From the right document" is checked by the script, the wording is not. A sentence can cite the right place and still read it wrongly.
- One author wrote the documents and the questions, and the documents are short and clear.
- One document with a hidden instruction was tried once: one question was answered correctly, one answer was discarded. That is an example, not a proof; a test set for injection belongs to M13.

## What can be shown

An answer in Turkish from an English runbook with the original paragraph beside it, and the same system saying "not known" instead of inventing a phone number.
