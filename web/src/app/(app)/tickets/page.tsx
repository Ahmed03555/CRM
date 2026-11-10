import type { Metadata } from "next";
import type { Column } from "@/components/tables/data-table";
import { ListView } from "@/components/tables/list-view";
import { Badge, type Tone } from "@/components/ui/badge";
import { PageHeader } from "@/components/ui/page-header";
import { getTickets } from "@/lib/data";
import { formatDate } from "@/lib/format";
import type { TicketRow } from "@/lib/types";

export const metadata: Metadata = { title: "Tickets" };

const priorityTone: Record<TicketRow["priority"], Tone> = { Low: "gray", Medium: "blue", High: "amber", Urgent: "red" };

const columns: Column<TicketRow>[] = [
  { key: "number", header: "#", cell: (t) => <span className="font-mono text-xs">{t.number}</span> },
  { key: "subject", header: "Subject", cell: (t) => <span className="font-medium">{t.subject}</span> },
  { key: "priority", header: "Priority", cell: (t) => <Badge tone={priorityTone[t.priority]}>{t.priority}</Badge> },
  { key: "status", header: "Status", cell: (t) => t.status },
  { key: "assignee", header: "Assignee", cell: (t) => t.assigneeName ?? <span className="text-slate-400">Unassigned</span>, className: "hidden md:table-cell" },
  {
    key: "sla",
    header: "SLA due",
    cell: (t) => (t.isSlaBreached ? <Badge tone="red">Breached</Badge> : formatDate(t.slaDueAtUtc)),
    className: "hidden lg:table-cell",
  },
];

export default function TicketsPage({ searchParams }: PageProps<"/tickets">) {
  return (
    <>
      <PageHeader title="Tickets" description="Support queue — most urgent and closest SLA first." />
      <ListView basePath="/tickets" searchParams={searchParams} load={getTickets} columns={columns} searchPlaceholder="Search subject or TCK-1234…" />
    </>
  );
}
