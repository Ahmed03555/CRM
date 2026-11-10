import Link from "next/link";

const NAV = [
  { href: "/", label: "Dashboard", icon: "M3 12l9-9 9 9M5 10v10h14V10" },
  { href: "/contacts", label: "Contacts", icon: "M16 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0zM4 21v-1a6 6 0 0 1 12 0v1" },
  { href: "/companies", label: "Companies", icon: "M3 21h18M5 21V7l8-4v18M19 21V11l-6-4" },
  { href: "/leads", label: "Leads", icon: "M13 10V3L4 14h7v7l9-11h-7z" },
  { href: "/deals", label: "Deals", icon: "M4 6h4v12H4zM10 6h4v8h-4zM16 6h4v5h-4z" },
  { href: "/tickets", label: "Tickets", icon: "M5 5h14v4a2 2 0 0 0 0 4v4H5v-4a2 2 0 0 0 0-4z" },
];

/** Static navigation → part of the prerendered shell, appears instantly on every page. */
export function Sidebar() {
  return (
    <aside className="hidden w-60 shrink-0 border-r border-slate-200 bg-white px-3 py-5 md:block dark:border-slate-800 dark:bg-slate-950">
      <Link href="/" className="mb-8 flex items-center gap-2 px-3 text-lg font-bold tracking-tight">
        <span className="inline-flex h-8 w-8 items-center justify-center rounded-lg bg-indigo-600 text-white">C</span>
        CRM
      </Link>
      <nav className="space-y-1">
        {NAV.map((item) => (
          <Link
            key={item.href}
            href={item.href}
            className="flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium text-slate-600 hover:bg-slate-100 hover:text-slate-900 dark:text-slate-300 dark:hover:bg-slate-800 dark:hover:text-white"
          >
            <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth={1.8} strokeLinecap="round" strokeLinejoin="round">
              <path d={item.icon} />
            </svg>
            {item.label}
          </Link>
        ))}
      </nav>
    </aside>
  );
}
