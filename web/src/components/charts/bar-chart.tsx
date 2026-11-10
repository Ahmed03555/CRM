"use client";

import { formatCompact } from "@/lib/format";

/**
 * Dependency-free SVG bar chart (~1 KB) instead of a 100 KB charting library.
 * Loaded lazily (see lazy-charts.tsx) so it is not part of the initial bundle.
 */
export default function BarChart({ title, data }: { title: string; data: { label: string; value: number }[] }) {
  const max = Math.max(1, ...data.map((d) => d.value));
  const width = 600;
  const height = 220;
  const barWidth = width / Math.max(data.length, 1);

  return (
    <figure className="rounded-xl border border-slate-200 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
      <figcaption className="mb-4 text-sm font-semibold">{title}</figcaption>
      {data.length === 0 ? (
        <p className="py-16 text-center text-sm text-slate-500">No data yet.</p>
      ) : (
        <svg viewBox={`0 0 ${width} ${height + 24}`} className="h-60 w-full" role="img" aria-label={title}>
          {data.map((d, i) => {
            const h = (d.value / max) * height;
            return (
              <g key={d.label}>
                <rect x={i * barWidth + 6} y={height - h} width={barWidth - 12} height={h} rx={4} className="fill-indigo-500" />
                <text x={i * barWidth + barWidth / 2} y={height + 16} textAnchor="middle" className="fill-slate-500 text-[11px]">
                  {d.label}
                </text>
                <title>{`${d.label}: ${formatCompact(d.value)}`}</title>
              </g>
            );
          })}
        </svg>
      )}
    </figure>
  );
}
