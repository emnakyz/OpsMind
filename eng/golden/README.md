# Golden set for answers

Synthetic documents and questions for `eng/answer-eval.mjs` ([ADR 0012](../../docs/adr/0012-recorded-evaluations.md)). The documents in `docs/samples`
belong to the set too. Some documents resemble each other on purpose: guest and employee accounts are locked for different times.

Each question has a `split`. Use `dev` to improve instructions, search or checks. Use `test` only to measure the result. Once a `test` question
has guided a change, move it to `dev` and write a new one.

`facts` lists what a right answer must state. Each fact is a list of spellings, one of which is enough; one of them must also be in the document.
`never` lists what makes an answer wrong. A question without `document` cannot be answered from the set.

`requests.json` holds support requests with the right category, affected people and ability to work, for `eng/triage-eval.mjs`. `plans.json` holds requests with
what a plan must mention, and planted steps, right and wrong, for the review, for `eng/plan-eval.mjs` ([ADR 0013](../../docs/adr/0013-support-requests.md)). The same rules
for `dev` and `test` apply.
