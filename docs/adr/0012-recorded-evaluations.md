# ADR 0012: Answers are recorded locally and scored in CI

- Status: Accepted
- Date: 2027-01-02

## Context

The quality of the answers from documents (ADR 0011) depends on the instructions, the search, the checks and the model. A change of any of them can
make answers worse while every test stays green. Until now a script checked whether the right document was cited, not whether the answer was right, and
its result was copied into a document by hand.

The project has no budget. A paid model is out of the question, and running the local models on a CI runner would mean downloading about 4.5 GB and
answering on a processor without graphics memory in every run.

## Decision

- **Golden set.** `eng/golden` holds synthetic documents and questions. Each question names the facts a right answer must state, in all accepted
  spellings. Some questions cannot be answered from the documents. Questions are split into `dev`, for tuning, and `test`, only for measuring.
- **Recording.** `eng/answer-eval.mjs` asks the real API with the real models on a developer's computer and writes the answers, and the passages the
  model was given, to `docs/evaluations/answers.json`.
- **Scoring.** CI scores the recording again with `eng/eval-report.mjs` and shows the report in the summary of the run. It also checks
  that every recorded passage is in a document of the set. The recorded answers themselves are trusted, so a pull request that changes them needs a reader.
- **Fingerprint.** The recording holds a hash of the files that change answers: questions, documents, instructions, checks, parsing, chunking, search,
  package versions and settings of the model server. If one of them differs, CI warns that the recording is out of date. This is also the version of the
  instructions. The list is kept by hand, and the recorder trusts that the API was built from the same files.
- **Warnings, not failures.** Below a target CI warns. A failure would push people to change the questions, and CI cannot measure again.
- **Comparing two versions.** Record the `dev` questions before and after a change, and give both files to the report. It lists the questions whose
  result differs. There is no switch in the product for that.

## Measures and targets

The targets were set before the first recording and apply to the `test` questions.

| Measure | Target |
|---|---|
| The search gave the model every fact | 90 % |
| The answer states every fact | 80 % |
| Every stated fact is in a source its sentence cites | 80 % |
| Refused, because no document has the answer | 80 % |

The check of ADR 0011 already discards an answer with a sentence that cites nothing, so that share is always 100 % and is not a measure here.

## Alternatives

- **A model as judge**, for example with Microsoft.Extensions.AI.Evaluation: not now. The only free judge is the small model that wrote the answers. It
  would first have to be compared with judgements of people. Reconsider it when a stronger free model fits on the computer.
- **Running the models in CI:** free for a public repository, but slow and dependent on a large download. Reconsider it if recordings are often out of date.
- **Comparing with a model answer word by word:** punishes right answers in other words and rewards wrong ones that look alike.

## Consequences

- A change of the instructions costs one local run of a few minutes before the warning disappears.
- Scoring by facts does not see a wrong addition to a right answer, unless `never` names it. Reading the recorded answers remains necessary.
- The set is small and has one author. It finds regressions; it does not prove quality on documents of a real company.
