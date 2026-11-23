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

## Simulated implementation (night build)

Wave 4 ships the whole custody surface against a **simulated provider** so the product is demoable
end-to-end before CUS-001 (provider evaluation) concludes. Everything chain-specific lives behind the
`ICustodyProvider` port in the Wallet module's Application layer
(`GenerateAddressAsync` / `BroadcastWithdrawalAsync` / `GetTransactionStatusAsync`); today it is
implemented by `SimulatedCustodyProvider` (Infrastructure):

- **Addresses** are deterministic pseudo-random HMAC(seed, userId+network) values shaped per network
  (`bc1q…` BTC, `0x…` ETH/BSC, `T…` TRON). Clearly synthetic; never send them funds. No key material
  exists anywhere in the application database (decision 4 holds).
- **Deposits** are invented by a leader-gated worker (dev-default-on): random asset/network/amount for
  a small set of addressed users, one confirmation per poll, ledger credit at the network's required
  confirmation count, idempotent by `deposit:{txHash}:{outputIndex}`.
- **Withdrawal broadcasts** return a random tx hash and report Confirmed after a configurable delay
  (default 30 s).

### What stays when a real provider (Fireblocks/BitGo) replaces the simulator

Only the adapter class and its DI registration change (`WalletModule.AddWalletModule` swap point):

- the double-entry ledger legs — deposit credit (user Available +, Custody −) and withdrawal settle
  (user Locked −(amount+fee), Custody +amount, Fees +fee) with their idempotency keys;
- confirmation tracking and the credit-at-required-confirmations rule (CUS-004), fed by the provider's
  webhooks/polls instead of the simulator;
- the withdrawal review flow: risk banding, two-distinct-admin approvals, rejection with unlock,
  audit trail and user notifications (CUS-005/006);
- reconciliation (RCN-001): with a real provider the custody side reads the provider's balance API
  instead of the local `custody_movements` mirror. The ledger side still needs a cross-module read of
  the system Custody account — `ILedgerApi` cannot report system account balances yet; that extension
  is the main follow-up for the Ledger module.

Deferred to the real integration: reorg handling, hot/cold split and rebalancing (CUS-008), address
whitelisting with cool-downs, 2FA enforcement server-side, AML screening (AML-001), and provider
policy-engine mirroring (decision 5).
