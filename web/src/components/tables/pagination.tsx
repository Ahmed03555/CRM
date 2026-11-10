import Link from "next/link";

/** Server-rendered pager: plain links (prefetched by Next.js), keeps every other filter in the URL. */
export function Pagination({ page, totalPages, totalCount, basePath, params }: {
  page: number;
  totalPages: number;
  totalCount: number;
  basePath: string;
  params: Record<string, string | undefined>;
}) {
  const href = (target: number) => {
    const search = new URLSearchParams();
    for (const [k, v] of Object.entries(params)) if (v) search.set(k, v);
    search.set("page", String(target));
    return `${basePath}?${search.toString()}`;
  };

  const linkClass = "rounded-md border border-slate-200 px-3 py-1.5 text-sm hover:bg-slate-50 dark:border-slate-700 dark:hover:bg-slate-800";

  return (
    <nav aria-label="Pagination" className="mt-4 flex items-center justify-between text-sm text-slate-500">
      <span>
        {totalCount.toLocaleString()} records · page {page} of {Math.max(totalPages, 1)}
      </span>
      <div className="flex gap-2">
        {page > 1 && <Link className={linkClass} href={href(page - 1)}>Previous</Link>}
        {page < totalPages && <Link className={linkClass} href={href(page + 1)}>Next</Link>}
      </div>
    </nav>
  );
}
