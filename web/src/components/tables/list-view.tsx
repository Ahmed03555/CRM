import { Suspense } from "react";
import type { Paged } from "@/lib/types";
import { Skeleton, TableSkeleton } from "@/components/ui/skeleton";
import { DataTable, type Column } from "./data-table";
import { ListSearch } from "./list-search";
import { Pagination } from "./pagination";

type SearchParams = Promise<Record<string, string | string[] | undefined>>;

/**
 * Reusable list screen: debounced search box + streamed, server-rendered table + pager.
 * Each feature page only declares its columns and its loader — no copy-pasted list code.
 */
export function ListView<T extends { id: string }>(props: {
  basePath: string;
  searchParams: SearchParams;
  load: (params: { page?: string; search?: string }) => Promise<Paged<T>>;
  columns: Column<T>[];
  searchPlaceholder: string;
}) {
  return (
    <>
      <div className="mb-4">
        <Suspense fallback={<Skeleton className="h-10 w-full max-w-sm" />}>
          <ListSearch placeholder={props.searchPlaceholder} />
        </Suspense>
      </div>
      <Suspense fallback={<TableSkeleton columns={props.columns.length} />}>
        <ListResults {...props} />
      </Suspense>
    </>
  );
}

async function ListResults<T extends { id: string }>({ basePath, searchParams, load, columns }: {
  basePath: string;
  searchParams: SearchParams;
  load: (params: { page?: string; search?: string }) => Promise<Paged<T>>;
  columns: Column<T>[];
}) {
  const params = await searchParams;
  const page = typeof params.page === "string" ? params.page : undefined;
  const search = typeof params.search === "string" ? params.search : undefined;
  const data = await load({ page, search });

  return (
    <>
      <DataTable rows={data.items} columns={columns} />
      <Pagination page={data.page} totalPages={data.totalPages} totalCount={data.totalCount} basePath={basePath} params={{ search }} />
    </>
  );
}
