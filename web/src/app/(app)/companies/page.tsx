import type { Metadata } from "next";
import type { Column } from "@/components/tables/data-table";
import { ListView } from "@/components/tables/list-view";
import { Avatar } from "@/components/ui/avatar";
import { Badge } from "@/components/ui/badge";
import { PageHeader } from "@/components/ui/page-header";
import { getCompanies } from "@/lib/data";
import type { CompanyRow } from "@/lib/types";

export const metadata: Metadata = { title: "Companies" };

const columns: Column<CompanyRow>[] = [
  {
    key: "name",
    header: "Company",
    cell: (c) => (
      <span className="flex items-center gap-3 font-medium">
        <Avatar name={c.name} src={c.logoUrl} />
        {c.name}
      </span>
    ),
  },
  { key: "domain", header: "Domain", cell: (c) => c.domain ?? "—" },
  { key: "industry", header: "Industry", cell: (c) => c.industry ?? "—", className: "hidden md:table-cell" },
  { key: "contacts", header: "Contacts", cell: (c) => c.contactCount, className: "text-right" },
  { key: "owner", header: "Owner", cell: (c) => c.ownerName ?? "—", className: "hidden lg:table-cell" },
  { key: "tags", header: "Tags", cell: (c) => <div className="flex flex-wrap gap-1">{c.tags.map((t) => <Badge key={t}>{t}</Badge>)}</div>, className: "hidden xl:table-cell" },
];

export default function CompaniesPage({ searchParams }: PageProps<"/companies">) {
  return (
    <>
      <PageHeader title="Companies" description="Accounts you sell to and support." />
      <ListView basePath="/companies" searchParams={searchParams} load={getCompanies} columns={columns} searchPlaceholder="Search by name or domain…" />
    </>
  );
}
