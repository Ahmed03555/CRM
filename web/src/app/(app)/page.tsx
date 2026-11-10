import type { Metadata } from "next";
import { Suspense } from "react";
import { LazyBarChart } from "@/components/charts/lazy-charts";
import { ChartSkeleton, KpiSkeleton } from "@/components/ui/skeleton";
import { PageHeader } from "@/components/ui/page-header";
import { getDashboard } from "@/lib/data";
import { formatMoney } from "@/lib/format";

export const metadata: Metadata = { title: "Dashboard" };

const MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

/**
 * The heading renders instantly (static shell); KPIs and charts stream in independently,
 * each with its own skeleton. getDashboard() is wrapped in cache(), so the three sections
 * share ONE API call.
 */
export default function DashboardPage() {
  return (
    <>
      <PageHeader title="Dashboard" description="Pipeline, revenue and service health at a glance." />
      <Suspense fallback={<KpiSkeleton count={8} />}>
        <Kpis />
      </Suspense>
      <div className="mt-6 grid gap-6 lg:grid-cols-2">
        <Suspense fallback={<ChartSkeleton />}>
          <RevenueChart />
        </Suspense>
        <Suspense fallback={<ChartSkeleton />}>
          <PipelineChart />
        </Suspense>
      </div>
    </>
  );
}

async function Kpis() {
  const { kpis } = await getDashboard();
  const cards = [
    { label: "Open pipeline", value: formatMoney(kpis.openPipelineAmount) },
    { label: "Weighted forecast", value: formatMoney(kpis.weightedPipelineAmount) },
    { label: "Won this month", value: formatMoney(kpis.wonThisMonth) },
    { label: "Win rate", value: `${kpis.winRatePercent}%` },
    { label: "Open deals", value: kpis.openDeals.toLocaleString() },
    { label: "New leads (month)", value: kpis.newLeadsThisMonth.toLocaleString() },
    { label: "Open tickets", value: `${kpis.openTickets} (${kpis.breachedTickets} breached)` },
    { label: "Overdue activities", value: kpis.overdueActivities.toLocaleString() },
  ];

  return (
    <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
      {cards.map((c) => (
        <div key={c.label} className="rounded-xl border border-slate-200 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
          <p className="text-xs font-medium uppercase tracking-wide text-slate-500">{c.label}</p>
          <p className="mt-2 text-2xl font-semibold">{c.value}</p>
        </div>
      ))}
    </div>
  );
}

async function RevenueChart() {
  const { revenue } = await getDashboard();
  return <LazyBarChart title="Won revenue — last 12 months" data={revenue.map((r) => ({ label: MONTHS[r.month - 1]!, value: r.won }))} />;
}

async function PipelineChart() {
  const { pipeline } = await getDashboard();
  return <LazyBarChart title="Open pipeline by stage" data={pipeline.map((s) => ({ label: s.stage, value: s.amount }))} />;
}
