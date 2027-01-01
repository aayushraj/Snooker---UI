const isDev = process.env.NODE_ENV === "development"
const api = process.env.API_URL || "http://localhost:5000"

/** @type {import('next').NextConfig} */
const nextConfig = isDev
  ? {
      // While developing, pass API calls to the backend so both share one address.
      skipTrailingSlashRedirect: true,
      async rewrites() {
        return [
          { source: "/api/:path*", destination: `${api}/api/:path*` },
          { source: "/hubs/:path*", destination: `${api}/hubs/:path*` },
        ]
      },
      async redirects() {
        return [{ source: "/t/:code", destination: "/table/?c=:code", permanent: false }]
      },
    }
  : {
      // The finished app is plain files in "out", served by the backend.
      output: "export",
      trailingSlash: true,
    }

export default nextConfig
