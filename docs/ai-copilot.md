# AI Copilot (tool-calling market agent)

The `/analyst` page and the slide-over drawer ("Ask AI") talk to a tool-calling agent that researches live
CoinBucket data and can act on the signed-in user's watchlist and price alerts.

## How it works

```
browser ──POST /api/market/agent/chat (SSE)──► RunMarketAgentEndpoint
                                                 │
                                   RunMarketAgentCommand (validated)
                                                 │
                                           MarketAgent loop  ◄──► OpenRouter (stream, tools)
                                                 │                  free models, auto failover
                                      IAgentTool implementations
                                (wrap existing queries/commands)
```

1. The model gets a system prompt, the recent conversation and the tool list.
2. Every streamed token is forwarded as an event; tool calls are executed server-side (sequentially, on the
   request's DbContext) and their compact JSON results are fed back to the model.
3. At most 6 model steps and 16 tool calls per turn; the last step forces a text answer.
4. If no model is reachable (no key, rate limits, outages, no tool support), the grounded quantitative analyst
   (`AnalyzeWithAiCommand`) answers instead, deterministically when models are slow or failing.

Events (`type` discriminator): `started`, `model`, `step`, `delta`, `reasoning`, `retry`, `tool_start`,
`tool_end`, `done`, `error`. See `Agent/AgentEvents.cs` and `frontend/src/features/analysis/agent/`.

## Tools

| Tool | Purpose | Auth |
|---|---|---|
| `search_coins` | resolve names/tickers to listed coins | – |
| `get_coin_overview` | price, 24h range, supply, ATH, categories | – |
| `analyze_coin` | RSI/MACD/SMA/EMA/Bollinger, S/R, risk, tokenomics, score | – |
| `compare_coins` | 2–4 coins side by side + correlation | – |
| `get_price_history` | performance over a window, down-sampled closes | – |
| `get_market_overview` | global stats, gainers, losers, trending | – |
| `get_market_sentiment` | sentiment index, breadth, sector rotation | – |
| `screen_coins` | technical screener (RSI zone, MACD, trend, liquidity, sector) | – |
| `list_coins` | top by market cap / gainers / losers / volume | – |
| `get_categories` | sectors, or the top coins of one sector | – |
| `convert_amount` | coin ↔ fiat ↔ coin at live prices and FX | – |
| `calculate_profit_loss` | position value and P&L, optional target price | – |
| `open_page` | one-click button to a CoinBucket page | – |
| `get_my_watchlist`, `update_watchlist` | read / add / remove watchlist coins | user |
| `list_my_price_alerts`, `create_price_alert`, `delete_price_alert` | manage price alerts | user |

Personal tools are only offered to authenticated callers and always use the user id from the request
(`IUserContext`), never from model arguments. Trading, funds and balances are out of scope by design.

To add a tool: implement `IAgentTool` in `Agent/Tools/`, wrap an existing use case, register it in
`Application/DependencyInjection.cs` and add an icon in `agent-message.tsx` (`TOOL_ICONS`).

## Configuration

- `OpenRouter:ApiKey` via user-secrets/env (`OpenRouter__ApiKey`), or a local `.env` with `OPENROUTER_API_KEY`
  (also accepted: `OPENROUTER_TOKEN`, `API_TOKEN`; case-insensitive). Never commit keys.
- `OpenRouter:DefaultModel` defaults to `openrouter/free`, which routes to a free model that supports tool
  calling; `FallbackModels` are tried in order. The UI can pick a model, but only configured models are used.
- Rate limit: `RateLimiting:Ai:PermitLimit` runs per minute per user (fallback IP), default 12.
