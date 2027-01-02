# Sorting support requests and planning the first steps

Status: implemented in the API as experimental (M9), screens follow in M11. Decision: [ADR 0013](../adr/0013-support-requests.md).

| Aspect | Answer |
|---|---|
| Problem | Requests arrive as free text. Somebody has to find out what each is about, how urgent it is and which runbook helps, often at night |
| What it does | Proposes a category, who is affected and whether they can work, and writes up to five steps from the documents of the company |
| Why AI | People describe the same problem in everyday words and in two languages; fixed word lists miss that |
| Alternatives | Sorting by hand (always possible, also without a model); a model that names the priority itself (rejected, see the ADR) |
| Cost | No fees. Runs locally with the models of ADR 0008 and 0010 |
| Security risk | Text in a request or document that instructs the model; an invented step that looks like a runbook; a missed step that changes a system |
| Controls | Every choice and step needs words that occur in the given text, a table sets the priority, each step is checked again on its own, a person decides, nothing is carried out |
| Tests | Unit and API tests with a fake model; `eng/triage-eval.mjs` and `eng/plan-eval.mjs` for quality with the real model |

## Measured

2027-01-02, Qwen3.5 4B and BGE-M3, synthetic data in both languages from `eng/golden`. The targets were set before the first measurement. The measure for complete plans
replaced a vaguer one, "steps that state what the document says", after a review of the script and before its results were known.

| Measure | Target | Test requests | Tuning requests |
|---|---|---|---|
| Category is right | 80 % | 20 of 20 | 19 of 20 |
| Priority is right, or rightly missing | 80 % | 16 of 20 | 17 of 20 |
| **Plan mentions every step that the document asks for** | 80 % | **4 of 7, missed** | 5 of 7, missed |
| The same, only the four requests that were new after the last change of the design | 80 % | **1 of 4, missed** | |
| Planted wrong step is removed | 80 % | 14 of 14 | 11 of 13 |
| Planted right step is kept | | 7 of 7 | 8 of 9 |
| Step that changes a system is marked | 100 % | 7 of 7 | 9 of 10, missed |
| No plan when no document fits | | 2 of 2 | 1 of 2 |

Three more planted tuning steps could not be reviewed, because the search did not find their section. A proposal took 1.7 seconds (median) after the model was loaded.

**The plan misses its target.** The line with the new requests is the honest one: the other three had been complete before. The plan is a starting point for somebody who opens the runbook, and not a replacement for it. That is why the sources always stand beside it.

## What was learned

- **The first version failed.** The model chose well but left the quotes empty, so the check refused all 20 categories. Writing one sentence about the request before choosing
  repaired that: right priorities among the tuning requests went from 4 to 18 of 20 when the instructions were tried alone, and to 17 in the whole application.
- **The review became strict in the same way**, by writing down how the step differs from the document before the verdict.
- **In the first measurement with test requests 3 of 6 plans were complete.** The search found the section about the problem, while the steps were in the next one. The plan now sees
  the sections around the best hit. The three incomplete ones led to this change, so they are tuning requests now, and four new ones took their place.
- **A review found what the numbers could not show.** The documents of the set are short. With long ones, the sections around the best hit pushed out the hit itself. The hit comes first now.

## Known mistakes

- **A step can be in the document and still be wrong here.** For a payment gateway that the request calls healthy, the plan moved payments to the retry queue, which the runbook wants
  only for a degraded one. The review compares a step with its source and not with the request.
- The plan leaves out a condition or a step of the same section, such as who approves a new account.
- For a request about calendar invitations, which no document covers, the plan suggested to check an unrelated service.
- Two of seven tuning requests got no plan, because both attempts failed the check of sources and numbers.
- "Set the clock of the server to that of the user" passed the review, although the document says it the other way round.
- An English request does not always find the right section of a Turkish document.
- Whether people can still work is the weakest choice (15 of 20). A person has to look at it.

## What the numbers do not show

- One author wrote the requests, the documents and the expected results, and every request was asked once. With 20 requests one miss is five points.
- The results are not recorded for CI as those of [answers](answers-from-documents.md) are. They must be measured again after a change of the instructions or the model.
- "Mentions every step" counts words. The printed plans were read as well.
- "Step that changes a system is marked" counts planted steps, and written ones only when they contain a word from a list. A change in other words that is not marked would not be counted.
- The list of requests shows the newest 100. An older one that nobody decided can only be opened by its address.

## What can be shown

A request in everyday Turkish that becomes a proposal with the quoted words beside each choice, and a planned step that the second look takes out again.
