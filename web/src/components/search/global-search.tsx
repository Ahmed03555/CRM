"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { SearchHit } from "@/lib/types";
import { useDebounce } from "@/hooks/use-debounce";

const TYPE_LABEL: Record<string, string> = {
  contact: "Contacts",
  company: "Companies",
  deal: "Deals",
  lead: "Leads",
  ticket: "Tickets",
};

/**
 * Debounced autocomplete for the top bar:
 *  - waits 300 ms after the last key stroke,
 *  - cancels the previous in-flight request (AbortController) so stale results never win,
 *  - client-side memo of recent terms → instant results when the user backspaces,
 *  - keyboard navigation (↑ ↓ Enter Esc).
 */
export function GlobalSearch() {
  const router = useRouter();
  const [term, setTerm] = useState("");
  // Results are memoised per term: backspacing to a previous term is instant (no request).
  const [results, setResults] = useState<Record<string, SearchHit[]>>({});
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(-1);
  const debounced = useDebounce(term.trim().toLowerCase(), 300);

  const searchable = debounced.length >= 2;
  const hits = searchable ? (results[debounced] ?? []) : [];
  const loading = searchable && !(debounced in results);

  useEffect(() => {
    if (debounced.length < 2 || debounced in results) return;

    const controller = new AbortController();
    api
      .get<{ hits: SearchHit[] }>(`/search?term=${encodeURIComponent(debounced)}&limit=5`, controller.signal)
      .then((result) => {
        setResults((r) => ({ ...r, [debounced]: result.hits }));
        setActive(-1);
      })
      .catch(() => undefined); // aborted (user kept typing) or failed

    return () => controller.abort();
  }, [debounced, results]);

  const onKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (e.key === "ArrowDown") {
      e.preventDefault();
      setActive((i) => Math.min(i + 1, hits.length - 1));
    } else if (e.key === "ArrowUp") {
      e.preventDefault();
      setActive((i) => Math.max(i - 1, 0));
    } else if (e.key === "Enter" && hits[active]) {
      router.push(hits[active].url);
      setOpen(false);
    } else if (e.key === "Escape") {
      setOpen(false);
    }
  };

  const groups = Object.entries(Object.groupBy(hits, (h) => h.type));

  return (
    <div className="relative w-full max-w-md">
      <input
        type="search"
        role="combobox"
        aria-expanded={open && hits.length > 0}
        aria-controls="global-search-results"
        aria-label="Search the CRM"
        placeholder="Search contacts, companies, deals…"
        value={term}
        onChange={(e) => {
          setTerm(e.target.value);
          setOpen(true);
        }}
        onFocus={() => setOpen(true)}
        onBlur={() => setTimeout(() => setOpen(false), 150)}
        onKeyDown={onKeyDown}
        className="w-full rounded-lg border border-slate-300 bg-slate-50 px-3 py-2 text-sm outline-none focus:border-indigo-500 focus:bg-white focus:ring-2 focus:ring-indigo-200 dark:border-slate-700 dark:bg-slate-800 dark:focus:bg-slate-900"
      />
      {loading && <span className="absolute right-3 top-2.5 h-4 w-4 animate-spin rounded-full border-2 border-indigo-500 border-t-transparent" />}

      {open && searchable && (
        <div id="global-search-results" role="listbox" className="absolute z-50 mt-2 w-full overflow-hidden rounded-xl border border-slate-200 bg-white shadow-xl dark:border-slate-700 dark:bg-slate-900">
          {hits.length === 0 && !loading && <p className="px-4 py-3 text-sm text-slate-500">No results for “{debounced}”.</p>}
          {groups.map(([type, items]) => (
            <div key={type}>
              <p className="bg-slate-50 px-4 py-1.5 text-xs font-semibold uppercase tracking-wide text-slate-500 dark:bg-slate-800">{TYPE_LABEL[type] ?? type}</p>
              {items!.map((hit) => (
                <Link
                  key={hit.id}
                  href={hit.url}
                  role="option"
                  aria-selected={hits[active]?.id === hit.id}
                  className={`block px-4 py-2 text-sm hover:bg-indigo-50 dark:hover:bg-slate-800 ${hits[active]?.id === hit.id ? "bg-indigo-50 dark:bg-slate-800" : ""}`}
                >
                  <span className="font-medium">{hit.title}</span>
                  {hit.subtitle && <span className="ml-2 text-slate-500">{hit.subtitle}</span>}
                </Link>
              ))}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
