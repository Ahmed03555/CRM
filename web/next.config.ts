import type { NextConfig } from "next";

/**
 * Production-grade Next.js config for the CRM front-end.
 * - Static assets (_next/static) are served from a CDN when CDN_URL is set.
 * - Images are re-encoded to AVIF first, WebP as fallback (much smaller than JPEG/PNG).
 * - The React Compiler memoizes components automatically → no unnecessary re-renders.
 * - "standalone" output → tiny Docker image (only the files the server needs).
 */
const apiUrl = new URL(process.env.API_URL ?? "http://localhost:5080");
const cdnUrl = process.env.CDN_URL;
const isProd = process.env.NODE_ENV === "production";

/**
 * Content-Security-Policy: only our own origin (+ the CDN / realtime API) may load scripts,
 * styles, images and connections; no framing, no plugins, no foreign form targets.
 * 'unsafe-inline' is required for the streamed RSC payload of partial prerendering.
 */
const realtimeOrigin = process.env.NEXT_PUBLIC_API_URL ? new URL(process.env.NEXT_PUBLIC_API_URL).origin : "";
const csp = [
  "default-src 'self'",
  `script-src 'self' 'unsafe-inline'${cdnUrl ? ` ${cdnUrl}` : ""}`,
  `style-src 'self' 'unsafe-inline'${cdnUrl ? ` ${cdnUrl}` : ""}`,
  `img-src 'self' data: blob:${cdnUrl ? ` ${cdnUrl}` : ""}`,
  `connect-src 'self'${realtimeOrigin ? ` ${realtimeOrigin} ${realtimeOrigin.replace(/^http/, "ws")}` : ""}`,
  "font-src 'self'",
  "object-src 'none'",
  "base-uri 'self'",
  "form-action 'self'",
  "frame-ancestors 'none'",
].join("; ");

const nextConfig: NextConfig = {
  output: "standalone",
  cacheComponents: true,
  partialPrefetching: true,
  reactCompiler: true,
  poweredByHeader: false,
  compress: true,
  assetPrefix: cdnUrl || undefined,
  images: {
    formats: ["image/avif", "image/webp"],
    minimumCacheTTL: 60 * 60 * 24 * 30,
    remotePatterns: [
      {
        protocol: apiUrl.protocol.replace(":", "") as "http" | "https",
        hostname: apiUrl.hostname,
        port: apiUrl.port,
        pathname: "/files/**",
      },
      ...(cdnUrl ? [new URL(`${cdnUrl.replace(/\/$/, "")}/**`)] : []),
    ],
  },
  // When the web app is opened directly (dev, no load balancer), serve uploaded files via the API.
  async rewrites() {
    return [{ source: "/files/:path*", destination: `${apiUrl.origin}/files/:path*` }];
  },
  // Note: Next.js already serves hashed /_next/static assets with "immutable, max-age=1y",
  // which is exactly what the CDN needs.
  async headers() {
    return [
      {
        source: "/:path*",
        headers: [
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
          { key: "X-Frame-Options", value: "DENY" },
          { key: "Permissions-Policy", value: "camera=(), microphone=(), geolocation=()" },
          // Dev server needs eval for fast refresh → strict policy in production builds only.
          ...(isProd
            ? [
                { key: "Content-Security-Policy", value: csp },
                { key: "Strict-Transport-Security", value: "max-age=31536000; includeSubDomains; preload" },
              ]
            : []),
        ],
      },
    ];
  },
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
