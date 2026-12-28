# License options

**Decision, 2026-12-28: Apache-2.0**, chosen by the owner. The text is in [LICENSE](../../LICENSE). This page keeps the
comparison that led to it. It is an engineering summary, not legal advice.

## Comparison

| | MIT | Apache-2.0 | AGPL-3.0 |
|---|---|---|---|
| Type | Permissive | Permissive | Strong copyleft that also covers network use |
| Use in closed-source products | Allowed | Allowed | Only if the combined work is offered under AGPL-3.0 |
| Patent grant | None stated | Explicit, and it ends for anyone who files a patent suit over the work | Explicit |
| Running a modified version as a service | No duty to share source | No duty to share source | Users of the service must be offered the modified source |
| Main duties when redistributing | Keep the copyright and license text | Keep the license and notices, and mark changed files | Provide source under the same license |
| Likely effect on adoption | Lowest barrier | Low barrier | Some companies do not allow AGPL software |

## Compatibility with dependencies

Licenses were read from package metadata on 2026-12-28.

| Package | Version checked | License | Status in this repository |
|---|---|---|---|
| `xunit.v3` | 4.0.1 | Apache-2.0 | Used by tests |
| `TngTech.ArchUnitNET.xUnitV3` | 0.13.4 | Apache-2.0 | Used by tests |
| `Serilog` | 4.3.0 | Apache-2.0 | Planned |
| `Serilog.AspNetCore` | 10.0.0 | Apache-2.0 | Planned |
| `react` | 19.3.1 | MIT | Planned |

The restored test project resolves to 24 packages, including transitive ones. All of them declare MIT or Apache-2.0.

All three options work with these dependencies:

- **MIT or Apache-2.0:** OpsMind's own code can carry either license. Dependencies keep their own licenses, so
  distributed builds must include the required notices.
- **AGPL-3.0:** MIT and Apache-2.0 code can be included in an AGPL-3.0 work. The reverse is not true: AGPL code
  cannot be moved into an Apache-2.0 project
  ([Apache Software Foundation on GPLv3 compatibility](https://www.apache.org/licenses/GPL-compatibility.html)).

Infrastructure that would run as a separate service (PostgreSQL, Redis, RabbitMQ, object storage, Seq) was not
checked. Review those licenses before shipping a bundled deployment.

## Recommendation

**Apache-2.0.** It is as easy to adopt as MIT, adds an explicit patent grant that companies often look for, and
matches the license of the direct .NET dependencies. MIT is a good choice if the shortest possible text matters
more. AGPL-3.0 fits only if preventing closed-source hosted versions matters more than wide adoption.

## Before deciding

- Copies already released under a license keep that license, even if the project changes it later.
- Changing the license after accepting outside contributions may need every contributor's agreement.
- After the decision, add the `LICENSE` file and update the license sections in `README.md` and `CONTRIBUTING.md`.

Full texts: [MIT](https://opensource.org/license/mit),
[Apache-2.0](https://www.apache.org/licenses/LICENSE-2.0),
[AGPL-3.0](https://www.gnu.org/licenses/agpl-3.0.html).
