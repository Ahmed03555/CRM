import type { Metadata } from "next";
import Link from "next/link";
import type { Column } from "@/components/tables/data-table";
import { ListView } from "@/components/tables/list-view";
import { Avatar } from "@/components/ui/avatar";
import { Badge } from "@/components/ui/badge";
import { PageHeader } from "@/components/ui/page-header";
import { getContacts } from "@/lib/data";
import type { ContactRow } from "@/lib/types";

export const metadata: Metadata = { title: "Contacts" };

const columns: Column<ContactRow>[] = [
  {
    key: "name",
    header: "Name",
    cell: (c) => (
      <Link href={`/contacts/${c.id}`} className="flex items-center gap-3 font-medium hover:text-indigo-600">
        <Avatar name={`${c.firstName} ${c.lastName}`} src={c.avatarUrl} />
        {c.firstName} {c.lastName}
      </Link>
    ),
  },
  { key: "email", header: "Email", cell: (c) => c.email ?? "—" },
  { key: "company", header: "Company", cell: (c) => c.companyName ?? "—" },
  { key: "owner", header: "Owner", cell: (c) => c.ownerName ?? "—", className: "hidden lg:table-cell" },
  { key: "tags", header: "Tags", cell: (c) => <div className="flex flex-wrap gap-1">{c.tags.map((t) => <Badge key={t} tone="indigo">{t}</Badge>)}</div>, className: "hidden xl:table-cell" },
];

export default function ContactsPage({ searchParams }: PageProps<"/contacts">) {
  return (
    <>
      <PageHeader title="Contacts" description="Everyone you do business with." />
      <ListView basePath="/contacts" searchParams={searchParams} load={getContacts} columns={columns} searchPlaceholder="Search by name, email or phone…" />
    </>
  );
}
