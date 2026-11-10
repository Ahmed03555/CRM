import type { Metadata } from "next";
import { Suspense } from "react";
import { BoardSkeleton } from "@/components/ui/skeleton";
import { PageHeader } from "@/components/ui/page-header";
import { getDealBoard } from "@/lib/data";
import { DealBoardView } from "./deal-board";

export const metadata: Metadata = { title: "Deals" };

export default function DealsPage() {
  return (
    <>
      <PageHeader title="Deals" description="Drag a deal to another stage to move it through the pipeline." />
      <Suspense fallback={<BoardSkeleton />}>
        <Board />
      </Suspense>
    </>
  );
}

async function Board() {
  const board = await getDealBoard();
  return <DealBoardView initial={board} />;
}
