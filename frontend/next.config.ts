import type { NextConfig } from "next";

// Docker Desktop on Windows/macOS doesn't forward file-change events into bind mounts, so dev
// file watching needs polling there. Opt-in via env (set in docker-compose.yml); leave it unset
// when the repo lives on a native Linux/WSL2 filesystem — polling costs CPU.
const pollIntervalMs = Number(process.env.NEXT_WATCH_POLL_INTERVAL_MS) || undefined;

const nextConfig: NextConfig = {
  cacheComponents: true,
  partialPrefetching: true,
  ...(pollIntervalMs ? { watchOptions: { pollIntervalMs } } : {}),
  // Campaigns became the Create studio; keep old links and bookmarks working.
  async redirects() {
    return [
      { source: "/campaigns", destination: "/create", permanent: false },
      { source: "/campaigns/new", destination: "/create/new", permanent: false },
      { source: "/campaigns/:id", destination: "/create/:id", permanent: false },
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
