"use client";

import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useEffect, useState, useTransition } from "react";
import { useDebounce } from "@/hooks/use-debounce";

/**
 * Filter box for list pages. Typing updates the URL ?search= only after a 300 ms pause
 * (debounce), so the server renders the filtered list once per pause, not once per key.
 * The URL stays shareable and the back button works.
 */
export function ListSearch({ placeholder = "Search…" }: { placeholder?: string }) {
  const router = useRouter();
  const pathname = usePathname();
  const params = useSearchParams();
  const [value, setValue] = useState(params.get("search") ?? "");
  const debounced = useDebounce(value.trim(), 300);
  const [pending, startTransition] = useTransition();

  useEffect(() => {
    if ((params.get("search") ?? "") === debounced) return;

    const next = new URLSearchParams(params);
    if (debounced) next.set("search", debounced);
    else next.delete("search");
    next.delete("page"); // new filter → back to page 1

    startTransition(() => router.replace(`${pathname}?${next.toString()}`, { scroll: false }));
  }, [debounced, params, pathname, router]);

  return (
    <div className="relative w-full max-w-sm">
      <input
        type="search"
        value={value}
        onChange={(e) => setValue(e.target.value)}
        placeholder={placeholder}
        aria-label={placeholder}
        className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm outline-none focus:border-indigo-500 focus:ring-2 focus:ring-indigo-200 dark:border-slate-700 dark:bg-slate-900 dark:focus:ring-indigo-900"
      />
      {pending && <span className="absolute right-3 top-2.5 h-4 w-4 animate-spin rounded-full border-2 border-indigo-500 border-t-transparent" />}
    </div>
  );
}
