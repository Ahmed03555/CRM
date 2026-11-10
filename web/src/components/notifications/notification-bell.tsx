"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import type { CursorPage, NotificationItem } from "@/lib/types";
import { formatDate } from "@/lib/format";

type Feed = { unreadCount: number; page: CursorPage<NotificationItem> };

/**
 * Notification bell with LIVE updates.
 * The SignalR client (~50 KB) is imported dynamically after the page is idle, so it never
 * delays the first paint; the list itself is only fetched when the menu is opened.
 */
export function NotificationBell() {
  const [unread, setUnread] = useState(0);
  const [items, setItems] = useState<NotificationItem[] | null>(null);
  const [open, setOpen] = useState(false);

  // Badge count on mount (tiny query backed by a partial index).
  useEffect(() => {
    const controller = new AbortController();
    api.get<Feed>("/notifications?pageSize=1", controller.signal).then((f) => setUnread(f.unreadCount)).catch(() => undefined);
    return () => controller.abort();
  }, []);

  // Real-time connection, lazy-loaded when the browser is idle.
  useEffect(() => {
    let stop: (() => Promise<void>) | undefined;
    let cancelled = false;

    const connect = async () => {
      const signalR = await import("@microsoft/signalr");
      const hubUrl = `${process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5080"}/hubs/notifications`;
      const connection = new signalR.HubConnectionBuilder()
        .withUrl(hubUrl, {
          accessTokenFactory: async () => (await fetch("/api/auth/realtime-token").then((r) => r.json())).token as string,
        })
        .withAutomaticReconnect()
        .configureLogging(signalR.LogLevel.Warning)
        .build();

      connection.on("notification", (n: NotificationItem) => {
        setUnread((u) => u + 1);
        setItems((list) => (list ? [{ ...n, isRead: false }, ...list] : list));
      });

      if (!cancelled) {
        await connection.start().catch(() => undefined);
        stop = () => connection.stop();
      }
    };

    // Connect when the browser is idle (or after 1.5 s on browsers without requestIdleCallback).
    const hasIdle = typeof window.requestIdleCallback === "function";
    const handle = hasIdle ? window.requestIdleCallback(() => void connect()) : window.setTimeout(() => void connect(), 1500);

    return () => {
      cancelled = true;
      if (hasIdle) window.cancelIdleCallback(handle);
      else window.clearTimeout(handle);
      void stop?.();
    };
  }, []);

  const toggle = async () => {
    const next = !open;
    setOpen(next);
    if (next && items === null) {
      const feed = await api.get<Feed>("/notifications?pageSize=10");
      setItems(feed.page.items);
    }
  };

  const markAllRead = async () => {
    await api.post("/notifications/read", { ids: null });
    setUnread(0);
    setItems((list) => list?.map((n) => ({ ...n, isRead: true })) ?? null);
  };

  return (
    <div className="relative">
      <button type="button" onClick={toggle} aria-label={`Notifications (${unread} unread)`} className="relative rounded-lg p-2 hover:bg-slate-100 dark:hover:bg-slate-800">
        <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth={1.8}>
          <path d="M15 17h5l-1.4-1.4A2 2 0 0 1 18 14.2V11a6 6 0 1 0-12 0v3.2a2 2 0 0 1-.6 1.4L4 17h5m6 0a3 3 0 1 1-6 0" />
        </svg>
        {unread > 0 && (
          <span className="absolute -right-0.5 -top-0.5 min-w-4 rounded-full bg-rose-500 px-1 text-center text-[10px] font-bold text-white">{unread > 99 ? "99+" : unread}</span>
        )}
      </button>

      {open && (
        <div className="absolute right-0 z-50 mt-2 w-80 overflow-hidden rounded-xl border border-slate-200 bg-white shadow-xl dark:border-slate-700 dark:bg-slate-900">
          <div className="flex items-center justify-between border-b border-slate-100 px-4 py-2 dark:border-slate-800">
            <span className="text-sm font-semibold">Notifications</span>
            <button type="button" onClick={markAllRead} className="text-xs text-indigo-600 hover:underline">Mark all read</button>
          </div>
          <ul className="max-h-96 overflow-y-auto">
            {items === null && <li className="px-4 py-6 text-center text-sm text-slate-500">Loading…</li>}
            {items?.length === 0 && <li className="px-4 py-6 text-center text-sm text-slate-500">You are all caught up.</li>}
            {items?.map((n) => (
              <li key={n.id} className={`border-b border-slate-50 px-4 py-3 text-sm dark:border-slate-800 ${n.isRead ? "" : "bg-indigo-50/50 dark:bg-indigo-950/30"}`}>
                <Link href={n.link ?? "#"} className="block">
                  <p className="font-medium">{n.title}</p>
                  <p className="text-slate-500">{n.message}</p>
                  <p className="mt-1 text-xs text-slate-400">{formatDate(n.createdAtUtc)}</p>
                </Link>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}
