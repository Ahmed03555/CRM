"use client";

export default function ErrorBoundary({ error, reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return (
    <div className="rounded-xl border border-rose-200 bg-rose-50 p-6 text-rose-900 dark:border-rose-900 dark:bg-rose-950 dark:text-rose-200">
      <h2 className="font-semibold">Something went wrong</h2>
      <p className="mt-1 text-sm">{error.message}</p>
      <button type="button" onClick={reset} className="mt-4 rounded-lg bg-rose-600 px-3 py-1.5 text-sm font-medium text-white">Try again</button>
    </div>
  );
}
