import type { Metadata } from "next";
import type { Column } from "@/components/tables/data-table";
import { ListView } from "@/components/tables/list-view";
import { Badge, type Tone } from "@/components/ui/badge";
import { PageHeader } from "@/components/ui/page-header";
import { getLeads } from "@/lib/data";
import { formatDate } from "@/lib/format";
import type { LeadRow } from "@/lib/types";

export const metadata: Metadata = { title: "Leads" };

const statusTone: Record<string, Tone> = { New: "blue", Contacted: "amber", Qualified: "green", Unqualified: "gray", Converted: "indigo" };

const scoreTone = (score: number): Tone => (score >= 70 ? "green" : score >= 40 ? "amber" : "gray");

const columns: Column<LeadRow>[] = [
  { key: "name", header: "Lead", cell: (l) => <span className="font-medium">{l.firstName} {l.lastName}</span> },
  { key: "company", header: "Company", cell: (l) => l.companyName ?? "—" },
  { key: "source", header: "Source", cell: (l) => l.source, className: "hidden md:table-cell" },
  { key: "status", header: "Status", cell: (l) => <Badge tone={statusTone[l.status] ?? "gray"}>{l.status}</Badge> },
  { key: "score", header: "Score", cell: (l) => <Badge tone={scoreTone(l.score)}>{l.score}</Badge> },
  { key: "created", header: "Created", cell: (l) => formatDate(l.createdAtUtc), className: "hidden lg:table-cell" },
];

export default function LeadsPage({ searchParams }: PageProps<"/leads">) {
  return (
    <>
      <PageHeader title="Leads" description="Prospects ranked by their score — work the hottest first." />
      <ListView basePath="/leads" searchParams={searchParams} load={getLeads} columns={columns} searchPlaceholder="Search leads…" />
    </>
  );
}
