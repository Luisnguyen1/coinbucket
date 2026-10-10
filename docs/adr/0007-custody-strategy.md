# 0007. Custody strategy

- **Status:** Proposed (decision in Phase 4 spike CUS-001)
- **Date:** 2026-10-10

## Context

Holding customer crypto is the highest-risk part of an exchange. Losses from key compromise are irreversible. Custody choices also affect licensing, insurance, supported chains, cost and time to market.

## Decision (proposed direction)

1. **Testnet first.** All deposit/withdrawal flows are built and tested end-to-end on testnets (Bitcoin testnet/signet, Ethereum Sepolia, TRON Nile/Shasta, BSC testnet) before any mainnet funds.
2. **Evaluate MPC custody providers** (e.g. Fireblocks, BitGo, Cobo, Copper) versus **self-hosted HD wallets** (BIP-32/44 derivation, own nodes or node providers, HSM-backed signing). Criteria: security model and certifications (SOC 2, ISO 27001), insurance, supported chains/tokens, policy engine (approval quorums, whitelists), API quality, cost, regulatory acceptance in target jurisdictions.
3. **Hot/cold split regardless of option:** a small hot wallet (target ≤ 5–10 % of assets) for automated withdrawals within limits; the rest in cold/MPC vaults requiring multi-party approval. Automated alerts and rebalancing policies.
4. **Isolation:** the Wallet module's custody adapter runs in a separate network zone with its own credentials; the application database never stores private keys or seed phrases.
5. **Withdrawal policy engine:** whitelists, cool-downs, 2FA + email confirmation, risk scoring, AML screening, multi-approval above thresholds — enforced server-side and, where possible, also in the custody provider's policy engine (defense in depth).

## Consequences

- ✅ A provider gives battle-tested key management, insurance and faster time to market.
- ⚠️ A provider means vendor lock-in and per-transaction/AUM cost; keep an `ICustodyProvider` abstraction in the Wallet module.
- ⚠️ Self-hosting means full responsibility for key ceremonies, HSMs, node operations and audits.

## Alternatives considered

- **Exchange-as-a-service / white-label** — fastest, least control; conflicts with building our own platform.
- **Non-custodial only** — avoids custody risk but is incompatible with a centralized order book exchange.
