# 0008. KYC provider integration behind an abstraction

- **Status:** Accepted (simulated provider shipped; real provider Pending)
- **Date:** 2026-11-11

## Context

KYC-001..005 require identity verification through an external provider (Sumsub or Onfido are the candidates). No provider has been selected or contracted yet, so there are no real credentials, SDK or webhook secret available. We still need the full server-side flow — applicant creation, signed webhook ingestion, status transitions, manual review, tier limits, re-verification — built, tested and reviewable now.

## Decision

- **The abstraction is the deliverable.** `IKycProvider` (Kyc.Application) covers the two operations we need: create an applicant (`CreateApplicantAsync`) and read their outcome (`GetApplicantStatusAsync`). Everything downstream — `KycOutcomeProcessor`, webhook receiver, review queue, limits, expiry worker — is provider-agnostic and permanent.
- **`SimulatedKycProvider` is the first implementation** (offline, in-memory). Decisions are injected through `POST /api/kyc/simulate/decision`, which is gated to `Kyc:Provider=Simulated` and then runs the *production* webhook processing path (`KycOutcomeProcessor`), so dev/test exercise the real code.
- **Webhooks:** `POST /api/kyc/webhook` verifies an HMAC-SHA256 of the raw body (hex in `X-Signature`, shared secret `Kyc:WebhookSecret`, constant-time compare) and is idempotent by provider event id (`kyc.kyc_webhook_events` PK fence). An empty secret disables the receiver (`Kyc.WebhookNotConfigured`).
- **No raw documents are ever stored on our side**; we keep only applicant references, statuses and reasons (KYC-002 acceptance).
- A real provider (Sumsub first choice) plugs in by: registering its client behind `IKycProvider`, mapping its webhook payload to `KycProviderOutcome`, and configuring the real secret. The endpoint and processing pipeline do not change.

## Consequences

- ✅ The whole KYC domain ships and stays testable offline, mirroring the `MarketData:Provider=Simulated` pattern.
- ✅ Swapping in Sumsub is an Infrastructure-only change plus config.
- ⚠️ The simulate endpoint must never be enabled in production (`Kyc:Provider` must not be `Simulated` there); it is the documented dev gate.
- ⚠️ Provider selection itself (Sumsub vs Onfido) stays open — pricing/licensing comparison deferred to onboarding of a real contract.

## Alternatives considered

- **Integrate Sumsub now with sandbox keys** — no contract/keys exist; dead end that would fake progress.
- **Model statuses without a provider concept** — would force a rewrite the day a real provider lands.
- **Store verification documents locally** — rejected: compliance burden without benefit; KYC-002 explicitly forbids it.
