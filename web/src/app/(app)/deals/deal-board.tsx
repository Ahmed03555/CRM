"use client";

import { useRouter } from "next/navigation";
import { useOptimistic, useTransition } from "react";
import { api } from "@/lib/api/client";
import { formatMoney } from "@/lib/format";
import type { DealBoard, DealCard } from "@/lib/types";

type Move = { dealId: string; toStageId: string };

/**
 * Kanban board with OPTIMISTIC drag & drop: the card moves instantly, the PATCH runs in the
 * background, and the server-rendered board is refreshed afterwards (rolled back on error).
 * The React Compiler memoizes columns/cards, so a move re-renders only what changed.
 */
export function DealBoardView({ initial }: { initial: DealBoard }) {
  const router = useRouter();
  const [, startTransition] = useTransition();
  const [board, applyMove] = useOptimistic(initial, (state: DealBoard, move: Move) => {
    let moved: DealCard | undefined;
    const columns = state.columns.map((col) => {
      const deal = col.deals.find((d) => d.id === move.dealId);
      if (!deal) return col;
      moved = deal;
      return { ...col, deals: col.deals.filter((d) => d.id !== move.dealId), dealCount: col.dealCount - 1, totalAmount: col.totalAmount - deal.amount };
    });
    return {
      ...state,
      columns: columns.map((col) =>
        col.stageId === move.toStageId && moved
          ? { ...col, deals: [moved, ...col.deals], dealCount: col.dealCount + 1, totalAmount: col.totalAmount + moved.amount }
          : col,
      ),
    };
  });

  const onDrop = (toStageId: string, dealId: string) => {
    startTransition(async () => {
      applyMove({ dealId, toStageId });
      try {
        await api.patch(`/deals/${dealId}/stage`, { stageId: toStageId });
      } finally {
        router.refresh();
      }
    });
  };

  return (
    <div className="flex gap-4 overflow-x-auto pb-4">
      {board.columns.map((col) => (
        <section
          key={col.stageId}
          onDragOver={(e) => e.preventDefault()}
          onDrop={(e) => onDrop(col.stageId, e.dataTransfer.getData("text/deal-id"))}
          className="flex w-72 shrink-0 flex-col rounded-xl bg-slate-100 p-3 dark:bg-slate-900"
        >
          <header className="mb-3 px-1">
            <div className="flex items-center justify-between">
              <h2 className="text-sm font-semibold">{col.stageName}</h2>
              <span className="text-xs text-slate-500">{col.dealCount}</span>
            </div>
            <p className="text-xs text-slate-500">
              {formatMoney(col.totalAmount)} · {col.probability}%
            </p>
          </header>
          <div className="space-y-2">
            {col.deals.map((deal) => (
              <article
                key={deal.id}
                draggable
                onDragStart={(e) => e.dataTransfer.setData("text/deal-id", deal.id)}
                className="cursor-grab rounded-lg border border-slate-200 bg-white p-3 text-sm shadow-sm active:cursor-grabbing dark:border-slate-700 dark:bg-slate-800"
              >
                <p className="font-medium">{deal.title}</p>
                <p className="mt-1 text-slate-500">{deal.companyName ?? "—"}</p>
                <p className="mt-2 font-semibold">{formatMoney(deal.amount, deal.currency)}</p>
              </article>
            ))}
          </div>
        </section>
      ))}
    </div>
  );
}
