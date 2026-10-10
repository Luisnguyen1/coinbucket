---
name: new-frontend-feature
description: Add a frontend feature or page to the CoinBucket React app — TanStack Router route, TanStack Query hooks against the typed API client, shadcn/ui components, real-time updates via SignalR, and Vitest tests. Use for any UI work in frontend/.
---

# Add a frontend feature

Read `frontend/README.md` first. Reference implementation: `frontend/src/features/market/` and `frontend/src/routes/`.

## Steps

1. **API types**: if the backend contract changed, start the API and run `cd frontend && npm run gen:api`. Never hand-edit generated files.
2. **Data hooks** in `src/features/<feature>/api/` or `hooks/`:
   - One `useXxx` hook per query, built on `useQuery` with a stable query key factory (e.g. `marketKeys.coin(slug)`).
   - Mutations use `useMutation`, invalidate or update affected query keys, and surface ProblemDetails `errors` to forms.
   - Real-time data: merge SignalR pushes into the Query cache (see `useMarketHub`). Don't keep a parallel state copy.
3. **Route**: add a file in `src/routes/` (file-based routing; `routeTree.gen.ts` regenerates on `npm run dev`/`build`). Protected pages check auth like `watchlist.tsx` does.
4. **Components**: compose from `src/components/ui` (shadcn). Add a new shadcn component with `npx shadcn@latest add <name>`. Keep components presentational; data comes from hooks.
5. **Formatting**: use helpers from `src/lib/format.ts` for currency, percent and compact numbers. Never format money ad hoc.
6. **Security**: the access token stays in memory (auth store). Never use localStorage for tokens, and never use `dangerouslySetInnerHTML` with API data.
7. **States**: every data view handles loading (skeletons), empty, and error states, and works at mobile width.
8. **Tests**: Vitest + Testing Library next to the code (`*.test.tsx`): pure helpers, plus one render test per non-trivial component with mocked data.
9. **Verify**: `cd frontend && npm run lint && npm run typecheck && npm run test && npm run build`. For visual changes, use the Playwright MCP (or the `/run` skill) to open http://localhost:5173 and check the page.
