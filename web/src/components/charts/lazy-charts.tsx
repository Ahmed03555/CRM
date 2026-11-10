"use client";

import dynamic from "next/dynamic";
import { ChartSkeleton } from "@/components/ui/skeleton";

/**
 * Code-split + lazy: the chart JavaScript is downloaded only when a dashboard renders it,
 * with a skeleton shown meanwhile. ssr:false — charts are purely visual, no SEO value.
 */
export const LazyBarChart = dynamic(() => import("./bar-chart"), {
  ssr: false,
  loading: () => <ChartSkeleton />,
});
