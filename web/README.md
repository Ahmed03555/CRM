# CRM Web (Next.js)

Server-rendered front-end for the CRM API.

| Concern | How |
|---|---|
| SSR + streaming | App Router with **Cache Components / Partial Prerendering**: the page shell is static and instant, data regions stream in behind `<Suspense>` |
| Skeleton loading | Every data region has a layout-matching skeleton (`components/ui/skeleton.tsx`) |
| Debounced autocomplete | `GlobalSearch` + `ListSearch` wait 300 ms, cancel stale requests (`AbortController`) and memoise results per term |
| No duplicated API code | `lib/data.ts` (server) + `lib/api/client.ts` (browser) + one generic BFF proxy route `/api/proxy/[...path]` |
| Parallel requests | `Promise.all` for independent calls (contact page), `cache()` de-duplication, independent Suspense boundaries |
| Timeouts | Every upstream call uses `AbortSignal.timeout(10s)` |
| Lazy loading | Charts via `next/dynamic` (`ssr:false`), SignalR client imported on idle, images `loading="lazy"` |
| Images | `next/image` → **AVIF/WebP**; uploaded files rendered with `<picture>` (AVIF → WebP → original) |
| No unnecessary re-renders | **React Compiler** (`reactCompiler: true`) auto-memoises components; optimistic Kanban updates |
| CDN | `CDN_URL` → `assetPrefix`; hashed `/_next/static` assets are immutable |
| Security | Tokens in **httpOnly** cookies, silent refresh in `proxy.ts`, security headers |

```bash
cp .env.example .env.local
npm ci
npm run dev        # http://localhost:3000
npm run build && npm start
```
