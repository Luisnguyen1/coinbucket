# 0006. Matching engine design

- **Status:** Proposed (implementation in Phase 3)
- **Date:** 2026-10-10

## Context

The spot exchange needs a matching engine that is correct, deterministic, fast (tens of thousands of orders/second per pair) and recoverable after crashes without losing or duplicating fills. Correctness matters more than raw latency.

## Decision (proposed)

- **One single-threaded matcher per trading pair**, holding the full order book **in memory** (price levels → FIFO queues, price-time priority). No locks inside the matcher; concurrency comes from running pairs in parallel.
- **Sequenced command log:** every input (place, cancel, amend, halt) gets a monotonic sequence number and is durably appended *before* processing. Storage candidates to benchmark in TRD-004: replicated append-only file, Kafka/Redpanda partition per pair, batched Postgres.
- **Deterministic processing:** the engine is a pure state machine (no wall clock, no randomness); timestamps come from the command. Replaying the log from a snapshot reproduces identical state and outputs.
- **Snapshots** every N commands / T seconds for fast recovery.
- **Outputs** (accepted/rejected, fills, book deltas) are sequenced events consumed by settlement (ledger, exactly-once by trade id), market data (depth, trades, candles) and user streams.
- **Pre-trade checks** (balance lock, pair filters, KYC limits) happen in the Trading module *before* a command enters the log; the engine still asserts its own invariants.
- Prices/quantities inside the engine may use **scaled integers** per pair (tick/lot units) for speed, converted to `decimal` at the boundary (ADR-0005).
- Runs **in-process** in the monolith during development; extracted to a dedicated service before production trading.

## Consequences

- ✅ Determinism enables replay testing, audits and hot-standby replicas.
- ✅ Simple concurrency model, very fast per pair.
- ⚠️ A hot pair is bounded by a single core — industry standard; shard by pair.
- ⚠️ Log, snapshot and failover design need care; covered by TRD-003/TRD-004 and chaos tests (OPS-003).

## Alternatives considered

- **Database-driven matching (row locks in Postgres)** — simple but slow and contention-prone.
- **Multi-threaded shared book with locks** — complex, non-deterministic, hard to recover.
- **Off-the-shelf engine** — evaluate during the P3 spike; licensing and customization trade-offs.
