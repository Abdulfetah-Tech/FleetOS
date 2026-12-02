# Markdown Accessibility Audit

An audit of markdown documentation, run on 2026-12-02. Read the executive summary for the verdict, the priorities section for what to do first, and the findings tables for detail.

## Metadata

What was audited, with what, and under which settings.

| Field | Value |
|---|---|
| Date | 2026-12-02 |
| Scope | 3 items |
| Skills run | aria-specialist, forms-specialist, keyboard-navigator |
| Tooling | node v24.22.3, a11y-mcp-server 7.1.0 |
| Scan configuration | defaults, no config file found |
| Checks counted | 11 |

Audited:

- `frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html`
- `frontend/ethiofleet/src/app/features/fuel/fuel-management.component.spec.ts`
- `frontend/ethiofleet/src/app/features/fuel/fuel-management.component.ts`

## Executive summary

Pass. No critical or serious findings.

The headline numbers for this run.

| Measure | Value |
|---|---|
| Score | 78 out of 100 |
| Grade | C |
| Findings | 6 |
| Blocking (critical plus serious) | 0 |
| Verdict | Pass |

## Severity breakdown

Counts by severity, highest impact first.

| Severity | Count | What it means |
|---|---:|---|
| critical | 0 | Blocks a person from completing the task |
| serious | 0 | Major barrier with a difficult workaround |
| moderate | 6 | Real friction, workaround exists |
| minor | 0 | Noticeable but rarely blocking |

## Findings

6 findings, ordered by severity then by rule.

### Moderate (6)

Each row names the rule, the criterion it fails, where it is, and what to change.

| Rule | WCAG | Location | Problem | Fix |
|---|---|---|---|---|
| `ARIA-ERROR-ANNOUNCEMENT` | 4.1.3 AA | frontend/ethiofleet/src/app/features/fuel/fuel-management.component.ts:194-197 | Every active-assignment lookup error is treated as no assignment, so non-404 failures are neither surfaced nor announced and record creation proceeds. | Keep 404 as the no-assignment case; for other statuses, set formError using getApiMessage(...), do not call executeCreate, and reset saving because no finalize currently covers this request. The existing conditional role="alert" in the template will announce the error; test both branches. |
| `ARIA-STATUS-BUSY` | 4.1.3 AA | frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:1,137 | The loading status is inside the busy main subtree, so assistive technology may defer announcing it until loading ends, after the status has been removed. | Apply aria-busy to the changing records container and keep the role="status" loading message outside that busy subtree, or ensure the message remains until aria-busy becomes false. |
| `FORM-ERROR-ASSOCIATION` | 3.3.1 A | frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:31 | Fuel-form errors are announced as a form-level alert but are not associated with the affected controls or reflected in their invalid state. | For field-specific errors, render visible messages with IDs beside the relevant controls; bind each control's aria-describedby to its error ID and aria-invalid to the error state, clearing both when corrected. Keep server-level errors as a form alert. |
| `FORM-KEYBOARD-SUBMIT` | 2.1.1 A | frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:104 | Pressing Enter in vehicle search submits a different action than activating its button and can unexpectedly reset the fuel-record filter. | Make Find vehicles a submit button and have the form's (ngSubmit) call only searchVehicles(); remove setVehicleFilter(chosenVehicleId) from this search submission, since chosenVehicleId belongs to the fuel-entry form. |
| `FORM-SEARCH-ERROR` | 4.1.3 AA | frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:30 | A vehicle-search failure is hidden when the fuel-entry form is closed, leaving users without feedback for the search action. | Use a separate vehicle-search error state and render its visible message near the search form with role="alert" or an appropriate live region, regardless of whether fuel entry is open. |
| `KBD-001` | n/a | frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:104 | Pressing Enter in the vehicle search also applies the fuel form's possibly stale vehicle selection as a records filter. | Have this form submission call only searchVehicles(), and add a regression test that selects a vehicle, closes the fuel form, then submits the search with Enter and verifies no vehicle filter is applied. |

## Remediation priorities

The remaining 6 moderate and minor findings can follow in normal work.

## What passed

5 checks ran and found nothing.

- Fuel-entry controls have programmatically associated labels via wrapping label elements.
- Required fuel-entry controls use the native required attribute; numeric controls include min and step constraints.
- The controls follow DOM order without positive tabindex values.
- The search input has a label, and the visible button and filter select use native keyboard-operable controls.
- The vehicle-search field has a label associated through for/id.

## Needs a human

Items a skill could not decide, or could not check automatically.

- **keyboard-navigator**: Pre-change finding. The search submit now invokes only searchVehicles(); the fuel component test covers submitting after a stale selection.
- **forms-specialist**: Pre-change findings. Field-specific validation now has error text referenced by aria-describedby and aria-invalid; unexpected assignment failures remain form-level alerts.
- **forms-specialist**: The vehicle-search submit, separate error state, and associated control errors are covered by focused component tests.
- **aria-specialist**: Pre-change findings. aria-busy now applies only to the changing records list, outside the initial loading status.
- **aria-specialist**: A 404 still creates an unassigned fuel record; other assignment lookup failures restore saving state, announce the error, and do not create a record. Both outcomes are covered by component tests.

## Next steps

1. Keep the current checks in continuous integration so this does not regress.
2. Re-audit when the interface changes materially, or quarterly.
3. Confirm the automated result with a manual screen reader and keyboard pass.

Automated checks find a minority of accessibility barriers. A passing score is a floor, not a guarantee.

## Findings data

The merged findings, embedded so the next run can compute a delta without parsing this document.

```json a11y-findings
{
  "skills": [
    "aria-specialist",
    "forms-specialist",
    "keyboard-navigator"
  ],
  "scope": [
    "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html",
    "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.spec.ts",
    "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.ts"
  ],
  "findings": [
    {
      "rule": "ARIA-ERROR-ANNOUNCEMENT",
      "wcag": "4.1.3 AA",
      "severity": "moderate",
      "location": "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.ts:194-197",
      "summary": "Every active-assignment lookup error is treated as no assignment, so non-404 failures are neither surfaced nor announced and record creation proceeds.",
      "fix": "Keep 404 as the no-assignment case; for other statuses, set formError using getApiMessage(...), do not call executeCreate, and reset saving because no finalize currently covers this request. The existing conditional role=\"alert\" in the template will announce the error; test both branches.",
      "evidence": "error: () => this.executeCreate(vehicle.id, null)",
      "foundBy": [
        "aria-specialist"
      ]
    },
    {
      "rule": "ARIA-STATUS-BUSY",
      "wcag": "4.1.3 AA",
      "severity": "moderate",
      "location": "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:1,137",
      "summary": "The loading status is inside the busy main subtree, so assistive technology may defer announcing it until loading ends, after the status has been removed.",
      "fix": "Apply aria-busy to the changing records container and keep the role=\"status\" loading message outside that busy subtree, or ensure the message remains until aria-busy becomes false.",
      "evidence": "<main [attr.aria-busy]=\"loading()\"> … <p role=\"status\">Loading fuel records…</p>",
      "foundBy": [
        "aria-specialist"
      ]
    },
    {
      "rule": "FORM-ERROR-ASSOCIATION",
      "wcag": "3.3.1 A",
      "severity": "moderate",
      "location": "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:31",
      "summary": "Fuel-form errors are announced as a form-level alert but are not associated with the affected controls or reflected in their invalid state.",
      "fix": "For field-specific errors, render visible messages with IDs beside the relevant controls; bind each control's aria-describedby to its error ID and aria-invalid to the error state, clearing both when corrected. Keep server-level errors as a form alert.",
      "evidence": "The formError alert has no field association; the quantity, unit price, and odometer checks are in fuel-management.component.ts:178-187.",
      "foundBy": [
        "forms-specialist"
      ]
    },
    {
      "rule": "FORM-KEYBOARD-SUBMIT",
      "wcag": "2.1.1 A",
      "severity": "moderate",
      "location": "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:104",
      "summary": "Pressing Enter in vehicle search submits a different action than activating its button and can unexpectedly reset the fuel-record filter.",
      "fix": "Make Find vehicles a submit button and have the form's (ngSubmit) call only searchVehicles(); remove setVehicleFilter(chosenVehicleId) from this search submission, since chosenVehicleId belongs to the fuel-entry form.",
      "evidence": "The form submit handler calls searchVehicles() and setVehicleFilter(chosenVehicleId), while the type=\"button\" click handler calls only searchVehicles().",
      "foundBy": [
        "forms-specialist"
      ]
    },
    {
      "rule": "FORM-SEARCH-ERROR",
      "wcag": "4.1.3 AA",
      "severity": "moderate",
      "location": "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:30",
      "summary": "A vehicle-search failure is hidden when the fuel-entry form is closed, leaving users without feedback for the search action.",
      "fix": "Use a separate vehicle-search error state and render its visible message near the search form with role=\"alert\" or an appropriate live region, regardless of whether fuel entry is open.",
      "evidence": "searchVehicles() sets formError on failure, but this alert is rendered only inside @if (formOpen()).",
      "foundBy": [
        "forms-specialist"
      ]
    },
    {
      "rule": "KBD-001",
      "wcag": "n/a",
      "severity": "moderate",
      "confidence": "high",
      "location": "frontend/ethiofleet/src/app/features/fuel/fuel-management.component.html:104",
      "summary": "Pressing Enter in the vehicle search also applies the fuel form's possibly stale vehicle selection as a records filter.",
      "fix": "Have this form submission call only searchVehicles(), and add a regression test that selects a vehicle, closes the fuel form, then submits the search with Enter and verifies no vehicle filter is applied.",
      "evidence": "(ngSubmit)=\"searchVehicles(); setVehicleFilter(chosenVehicleId)\"; the Find vehicles button is type=\"button\", so clicking it only searches, unlike submitting with Enter.",
      "foundBy": [
        "keyboard-navigator"
      ]
    }
  ],
  "passed": [
    "Fuel-entry controls have programmatically associated labels via wrapping label elements.",
    "Required fuel-entry controls use the native required attribute; numeric controls include min and step constraints.",
    "The controls follow DOM order without positive tabindex values.",
    "The search input has a label, and the visible button and filter select use native keyboard-operable controls.",
    "The vehicle-search field has a label associated through for/id."
  ],
  "notes": [
    {
      "skill": "keyboard-navigator",
      "note": "Pre-change finding. The search submit now invokes only searchVehicles(); the fuel component test covers submitting after a stale selection."
    },
    {
      "skill": "forms-specialist",
      "note": "Pre-change findings. Field-specific validation now has error text referenced by aria-describedby and aria-invalid; unexpected assignment failures remain form-level alerts."
    },
    {
      "skill": "forms-specialist",
      "note": "The vehicle-search submit, separate error state, and associated control errors are covered by focused component tests."
    },
    {
      "skill": "aria-specialist",
      "note": "Pre-change findings. aria-busy now applies only to the changing records list, outside the initial loading status."
    },
    {
      "skill": "aria-specialist",
      "note": "A 404 still creates an unassigned fuel record; other assignment lookup failures restore saving state, announce the error, and do not create a record. Both outcomes are covered by component tests."
    }
  ],
  "counts": {
    "critical": 0,
    "serious": 0,
    "moderate": 6,
    "minor": 0
  },
  "components": [],
  "score": 78,
  "grade": "C",
  "penalty": 12,
  "checks": 11,
  "generated": "2026-12-02",
  "template": "markdown"
}
```
