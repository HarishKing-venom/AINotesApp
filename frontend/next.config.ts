import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Allow the frontend to call the API even with a self-signed cert in development
  experimental: {},
  async rewrites() {
    const apiBase = process.env.NEXT_PUBLIC_API_BASE_URL ?? "https://localhost:5001";
    return [
      {
        source: "/api/:path*",
        destination: `${apiBase}/api/:path*`,
      },
      {
        source: "/health",
        destination: `${apiBase}/health`,
      },
    ];
  },
};

export default nextConfig;
