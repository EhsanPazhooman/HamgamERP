# G00-R1 Remediation Proposal

**Prepared:** 2026-10-18  
**Purpose:** Propose governance and repository hygiene corrections after the SDD foundation audit.  
**Disposition:** Proposal for human review; no baseline semantics, constitution approval, or business/architecture decision is changed by this document.

## 1. Source authority matrix

Approval of a decision baseline and publication/approval status of a compiled document are separate facts. The matrix records only what the inspected files state; it does not infer that a draft document is approved merely because it contains, cites, or maps approved decisions.

| Source | Stated document/publication status | Stated decision-baseline status | Authority for use pending reconciliation |
|---|---|---|---|
| `Product_Vision.md` | `Approved Baseline / Initial Vision`; footer calls v0.1 an initial specification based on approved decisions | `Decision Baseline: Approved` (§23, footer) | Approved vision decisions and explicit source content, subject to its stated deferrals. |
| `Domain_Glossary.md` | `Approved Baseline / Initial Glossary`; footer says initial canonical glossary based on approved decisions | `Decision Baseline: Approved` (§16, footer) | Approved decisions and terms marked Confirmed; individual Proposed/Deferred terms remain non-binding as directed by §14 and §15. |
| `Domain_Model.md` | `Baseline Version: 0.1 Candidate`; `Status: Proposed for Approval`; §1 says the document is not final and not an implementation model | The file is titled “Domain Model Decision Baseline”; §32 says it would be the basis of the v0.1 model “if approved,” but no approval record is shown | **Not established as approved.** Do not treat candidate decisions as binding solely because later documents call it an approved source. Governance reconciliation is required. |
| `Business_Rules.md` | Header `Status: Draft for Review`; footer `Business Rules v0.1: Draft for Review` | Header/footer state `Decision Baseline: Approved` / `Business Rules Decision Baseline: Approved` | Baseline decision approval is asserted, but compiled rules document publication remains draft. Apply only rules that can be traced to the approved decision record or separately confirmed source; resolve the draft/baseline relationship before broad reliance. |
| `Business_Requirements.md` | Header and footer `Status` / `Business Requirements v0.1: Draft for Review` | Header/footer state `Business Requirements Decision Baseline: Approved` | Same distinction as Business Rules: do not upgrade all draft prose by implication; verify each relied-upon requirement against its approved decision record or other approved authority. |
| `Hamgam_ERP_Functional_Specifications_v0.1.md` | `Initial Specification based on Approved Functional Specifications Decision Baseline`; individual FSPECs marked `Confirmed for v0.1`; §11 provides 98/98 BREQ traceability | `FSD-D001 .. FSD-D092 — Approved` (header; §2 identifies approved decisions) | Approved decision content and confirmed FSPEC content may guide functional behavior within upstream authority. The header does not claim implementation approval or test completion. |
| `Technical_Architecture.md` | `Status: Approved`; §1246 final architecture status | `Decision Baseline: Approved`; TAD-D001…TAD-D040 (header and §34) | Approved architecture decisions and stated architecture constraints are binding, subordinate to upstream business/domain semantics. |
| `Hamgam_ERP_API_Specifications_v0.1_Approved.md` | `APPROVED — Authoritative Semantic API Specification v0.1`; explicit user sign-off 2026-10-09 (header, §§1, 18) | API-D001…API-D036 and consolidated decision baseline separately approved (header, §§1, 15) | Approved logical semantic contract only. Physical endpoint/wire binding and implementation are expressly outside its approval (§§1, 14, 18). |
| `Hamgam_ERP_UI_Specifications_v0.1.md` | `ISSUED v0.1`; official specification based on approved UI decisions; implementation and detailed visual validation pending (header, §§1, 26) | 37 UI decisions and consolidated traceability baseline explicitly approved by user on 2026-10-09 (header; §1) | Issued specification and approved UI decisions govern conceptual behavior and mappings; no rendered UI, physical API, certification, or executed test is thereby approved (§§1, 26). |

### Authority interpretation

`AGENTS.md` currently calls all nine files in `docs/baseline/` authoritative, while the documents distinguish approved decision baselines from draft/candidate/issued/approved documents. The safe interpretation is layered:

1. The approved source precedence and explicitly approved decision records control business meaning.
2. Document status says whether a compiled artifact itself is approved for normative reliance; it is not interchangeable with approval of a decision baseline referenced inside it.
3. Within any document, explicit status labels such as Confirmed, Proposed and Deferred still apply to the relevant content.
4. A conflict between document status and embedded decision claims is an open governance issue. Record it and obtain the responsible authority’s disposition; do not infer approval from filename, downstream citation, or `AGENTS.md`’s broad directory designation.
5. Nothing in this matrix changes the existing precedence order or authorizes semantics that a source labels Proposed/Deferred.

## 2. Proposed governance wording

The following is proposed text for consideration in `AGENTS.md` or a separately approved governance register. It is not applied here:

> `docs/baseline/` contains the controlled product and specification source set. Authority is determined by the approved source precedence and by the approval status of the relevant decision record and document. Approval of a decision baseline does not, by itself, approve every statement in a containing draft or candidate document. Use explicitly approved decisions and content marked Confirmed within their stated scope; treat Proposed, Deferred, Draft, and Candidate content as non-binding unless the responsible project authority has explicitly approved that specific content. When document status and embedded decision status conflict, record the affected sources and obtain a documented governance disposition before relying on the disputed content. Do not resolve the conflict by inference or by changing business semantics.

This formulation preserves the existing source hierarchy and business rules while separating decision approval from publication status.

## 3. Ignore-file inspection and root correction

The repository root had no `.gitignore` at inspection. `.specify/.gitignore` is a separate, Spec Kit managed/local file; its current contents ignore `feature.json` and `extensions/*/local-config.yml` only. Those patterns do not protect normal .NET `bin`, `obj`, or `TestResults` directories and do not match root application secret files.

Added a root `.gitignore` with only repository-wide .NET output and local-secret patterns:

```gitignore
# .NET build and test output
**/bin/
**/obj/
**/TestResults/
.vs/
*.user

# Local environment and application secrets
.env
.env.*.local
.env.local
appsettings.*.Local.json
```

No `.specify` managed file was edited. Verify the actual applicable pattern with `git check-ignore -v` against representative nested paths (commands in §8). Ignore rules do not untrack files already committed and do not replace secret scanning or correct secret storage.

## 4. Existing managed-file changes

Read-only diff inspection found two pre-existing modified Spec Kit files:

| Path | Observed change | Assessment |
|---|---|---|
| `.specify/integrations/codex.manifest.json` | Only `installed_at` changed from `2026-10-16T17:35:57.501570+00:00` to `2026-10-18T16:30:02.615603+00:00`; integration version remains 1.0.10 and the displayed file hashes are unchanged | **Likely expected generated refresh metadata**, but confirm against the Specify CLI operation that produced it. Keep or discard according to repository policy; do not hand-edit a managed manifest. |
| `.specify/.gitignore` | Removed the previous `bin/`, `obj/`, `.vs/`, `TestResults/`, `*.user`, `.env`, `.env.*`, `appsettings.*.Local.json` patterns; added explanatory comments, `feature.json`, and `extensions/*/local-config.yml` | **Needs review.** It appears to be a generated refresh to the current Spec Kit template, but it drops repository-wide build/test and local-secret protection. The diff alone cannot establish whether this was intended. Keep the managed file unchanged pending review; root `.gitignore` now supplies those protections. |

The manifest timestamp is evidence of a refresh date, not evidence that every managed file change is correct. The changed `.specify/.gitignore` remains a human review item.

## 5. Why the prior audit report was absent from the earlier status output

`docs/planning/SDD_Foundation_Audit.md` exists in the working tree, is not tracked (`git ls-files --error-unmatch` reports no index entry), is not ignored (`git check-ignore` returns no matching rule), and appears as `?? docs/planning/SDD_Foundation_Audit.md` in a valid status query.

The earlier status/diff attempt was blocked by Git’s “dubious ownership” guard and emitted a fatal error before returning a status. Therefore the report’s absence from that output was not evidence that Git ignored or tracked it; the previous audit summary overstated what that failed query established. Subsequent command-scoped `safe.directory` inspection provides the valid status above.

## 6. Constitution ratification metadata

Current metadata in `.specify/memory/constitution.md` is `Version: 1.0.0`, `Ratified: TODO(RATIFICATION_DATE): Original adoption date not supplied`, `Last Amended: 2026-10-16`; the sync-impact comment repeats the unresolved date. The Governance section requires explicit approval by the responsible project authority and version changes for amendments. No ratifier or approval record is present in the inspected constitution.

Proposed exact correction after a real approval event (do not apply before then):

```markdown
**Version**: 1.0.0 | **Ratified**: YYYY-MM-DD | **Last Amended**: YYYY-MM-DD
```

Replace `YYYY-MM-DD` only with the actual approval/ratification date, not the preparation date. The sync-impact report should then say, with the same evidence:

```text
- Ratification: approved by <responsible project authority> on YYYY-MM-DD (approval record: <durable reference>).
```

Proposed ratification record template:

| Field | Required value |
|---|---|
| Constitution version considered | 1.0.0 |
| Decision | Ratify / return for revision |
| Responsible project authority | Name or role established by project governance |
| Approval date | Actual date of explicit approval |
| Approval record | Durable issue, decision record, or other project-controlled reference |
| Scope acknowledged | Governance principles only; no amendment of baseline business semantics |

Until a responsible authority records explicit approval, leave the TODO intact and treat the constitution as proposed governance guidance, not as ratified policy. No ratification, date assignment, or constitution edit was made in this task.

## 7. Proposed exact `AGENTS.md` correction

The current “Authoritative Sources” wording identifies a directory as wholly authoritative without carrying the individual files’ Draft/Candidate/Issued/Approved distinctions. Proposed replacement, not applied:

```markdown
## Authoritative Sources
- `docs/baseline/` contains the controlled nine-document product and specification source set. Apply the documented source precedence and each source's actual approval status; an approved decision baseline does not automatically approve every statement in a draft or candidate containing document. Proposed, deferred, draft, and candidate material is non-binding unless the responsible project authority explicitly approves the relevant content. If document and decision-baseline statuses conflict, record the conflict and obtain a documented governance disposition before relying on the disputed content; do not infer approval or change business semantics.
- `docs/planning/Implementation_Plan_v0.1.md` is a proposed implementation roadmap, not an approved source of new business rules.
```

This wording needs owner review against the actual authority model. In particular, the project authority must decide how much of Business Rules/Requirements draft documents is already binding through their approved decision baselines; this proposal does not settle that question.

## 8. Verification commands

Run from the repository root. The safe-directory setting is command-scoped and does not alter global Git configuration.

```powershell
git -c safe.directory='D:/Programming_Lab/Hamgam ERP' status --short --untracked-files=all
git -c safe.directory='D:/Programming_Lab/Hamgam ERP' diff -- .gitignore .specify/.gitignore .specify/integrations/codex.manifest.json
git -c safe.directory='D:/Programming_Lab/Hamgam ERP' check-ignore -v src/Example/bin/Debug/net8.0/Example.dll src/Example/obj/project.assets.json src/Example/TestResults/test.trx .env .env.local appsettings.Development.Local.json
git -c safe.directory='D:/Programming_Lab/Hamgam ERP' ls-files --error-unmatch docs/planning/SDD_Foundation_Audit.md
git -c safe.directory='D:/Programming_Lab/Hamgam ERP' check-ignore -v docs/planning/SDD_Foundation_Audit.md
```

Expected: representative build/test/secret paths identify the new root patterns; `ls-files --error-unmatch` reports the audit is not tracked; `check-ignore` reports no rule for the audit; status lists it as untracked. The last two commands may return nonzero when the expected path is not tracked/ignored; interpret their messages rather than treating that expected result as a failed audit.

## 9. Remaining blockers

1. Responsible authority must reconcile approval status for Domain Model, Business Rules and Business Requirements, distinguishing decision approval from document publication without promoting draft content by implication.
2. Constitution ratification remains unrecorded; an authorized person must decide whether to ratify version 1.0.0 or return it for revision and must provide a durable approval reference and actual date.
3. Repository owner must review the generated `.specify/.gitignore` replacement and decide whether the manifest timestamp-only refresh belongs in the working tree.
4. The root ignore patterns protect future untracked matches only; inspect `git ls-files` if any local secrets or generated files may already be tracked.
5. Open API physical binding, identity/authentication/authorization, persistence/snapshot strategy, stock bootstrap, NFR and publication recovery decisions remain open as identified by the foundation audit and Implementation Plan §5. They are later design gates, not resolved by this remediation proposal.

## 10. Human approval checklist

- [ ] Confirm the nine-row source-authority matrix against project decision records.
- [ ] Decide/document the binding status of Domain Model v0.1 and the Business Rules/Requirements decision baselines versus their draft documents.
- [ ] Approve, revise, or reject the proposed `AGENTS.md` wording; apply any approved change separately.
- [ ] Decide whether to ratify constitution v1.0.0; identify the responsible authority and durable approval record. If ratified, insert only the actual date and record.
- [ ] Review `.specify/.gitignore` against the intended Specify CLI refresh; leave managed files to the managed workflow.
- [ ] Decide whether to retain the manifest timestamp-only change.
- [ ] Confirm root ignore behavior and verify no local secret/generated path is already tracked.
- [ ] Acknowledge remaining API/security/persistence/NFR/bootstrap/event-publication gates before the relevant design or implementation work.

**Recommendation:** G00-R1 is prepared for human review. It is not a ratification or approval record and does not authorize changes to business rules, architecture, feature specifications, or implementation.
