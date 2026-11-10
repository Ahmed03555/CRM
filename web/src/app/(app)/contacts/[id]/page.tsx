import Link from "next/link";
import { Suspense } from "react";
import { Avatar } from "@/components/ui/avatar";
import { Badge } from "@/components/ui/badge";
import { Picture } from "@/components/ui/picture";
import { Skeleton } from "@/components/ui/skeleton";
import { getActivities, getAttachments, getContact } from "@/lib/data";
import { formatDate } from "@/lib/format";

export default function ContactPage({ params }: PageProps<"/contacts/[id]">) {
  return (
    <>
      <Link href="/contacts" className="mb-4 inline-block text-sm text-slate-500 hover:text-indigo-600">← All contacts</Link>
      <Suspense fallback={<ContactSkeleton />}>
        <ContactDetails params={params} />
      </Suspense>
    </>
  );
}

/**
 * Contact header, timeline and attachments are INDEPENDENT → fetched in parallel with
 * Promise.all (total time = slowest call, not the sum of the three).
 */
async function ContactDetails({ params }: { params: PageProps<"/contacts/[id]">["params"] }) {
  const { id } = await params;
  const [contact, activities, attachments] = await Promise.all([
    getContact(id),
    getActivities(`contactId=${id}`),
    getAttachments("Contact", id),
  ]);
  const name = `${contact.firstName} ${contact.lastName}`;

  return (
    <div className="grid gap-6 lg:grid-cols-3">
      <section className="rounded-xl border border-slate-200 bg-white p-6 lg:col-span-1 dark:border-slate-800 dark:bg-slate-900">
        <div className="flex items-center gap-4">
          <Avatar name={name} src={contact.avatarUrl} size={56} />
          <div>
            <h1 className="text-xl font-semibold">{name}</h1>
            <p className="text-sm text-slate-500">{contact.jobTitle ?? "—"} {contact.companyName && `at ${contact.companyName}`}</p>
          </div>
        </div>
        <dl className="mt-6 space-y-3 text-sm">
          <Row label="Email" value={contact.email} />
          <Row label="Phone" value={contact.phone} />
          <Row label="Owner" value={contact.ownerName} />
          <Row label="Source" value={contact.source} />
          <Row label="Created" value={formatDate(contact.createdAtUtc)} />
        </dl>
        <div className="mt-6 grid grid-cols-3 gap-2 text-center">
          <Stat label="Open deals" value={contact.openDealCount} />
          <Stat label="Open tickets" value={contact.openTicketCount} />
          <Stat label="To-dos" value={contact.pendingActivityCount} />
        </div>
      </section>

      <section className="space-y-6 lg:col-span-2">
        <div className="rounded-xl border border-slate-200 bg-white p-6 dark:border-slate-800 dark:bg-slate-900">
          <h2 className="mb-4 font-semibold">Timeline</h2>
          {activities.items.length === 0 ? (
            <p className="text-sm text-slate-500">No activities yet.</p>
          ) : (
            <ol className="space-y-3">
              {activities.items.map((a) => (
                <li key={a.id} className="flex items-start justify-between gap-4 text-sm">
                  <div>
                    <Badge tone={a.isOverdue ? "red" : a.completedAtUtc ? "green" : "blue"}>{a.type}</Badge>
                    <span className="ml-2 font-medium">{a.subject}</span>
                  </div>
                  <span className="shrink-0 text-slate-500">{formatDate(a.dueAtUtc)}</span>
                </li>
              ))}
            </ol>
          )}
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-6 dark:border-slate-800 dark:bg-slate-900">
          <h2 className="mb-4 font-semibold">Files</h2>
          <div className="grid grid-cols-2 gap-4 sm:grid-cols-4">
            {attachments.map((file) =>
              file.contentType.startsWith("image/") && file.url ? (
                <Picture key={file.id} alt={file.fileName} avif={file.avifUrl} webp={file.thumbnailUrl ?? file.webpUrl} fallback={file.url} width={320} height={200} className="h-32 w-full rounded-lg object-cover" />
              ) : (
                <a key={file.id} href={file.url} className="flex h-32 items-center justify-center rounded-lg border border-dashed border-slate-300 p-2 text-center text-xs text-slate-600 hover:border-indigo-400">
                  {file.fileName}
                </a>
              ),
            )}
            {attachments.length === 0 && <p className="col-span-full text-sm text-slate-500">No files attached.</p>}
          </div>
        </div>
      </section>
    </div>
  );
}

function Row({ label, value }: { label: string; value?: string }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-slate-500">{label}</dt>
      <dd className="text-right font-medium">{value ?? "—"}</dd>
    </div>
  );
}

function Stat({ label, value }: { label: string; value: number }) {
  return (
    <div className="rounded-lg bg-slate-50 p-3 dark:bg-slate-800">
      <p className="text-lg font-semibold">{value}</p>
      <p className="text-xs text-slate-500">{label}</p>
    </div>
  );
}

function ContactSkeleton() {
  return (
    <div className="grid gap-6 lg:grid-cols-3">
      <Skeleton className="h-96 lg:col-span-1" />
      <div className="space-y-6 lg:col-span-2">
        <Skeleton className="h-56" />
        <Skeleton className="h-48" />
      </div>
    </div>
  );
}
