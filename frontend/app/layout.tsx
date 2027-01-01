import type { Metadata, Viewport } from "next"
// Fonts are part of the app, so the club PC needs no internet to show them.
import "@fontsource-variable/figtree"
import "@fontsource/saira-semi-condensed/600.css"
import { Toaster } from "@/components/ui/sonner"
import "./globals.css"

export const metadata: Metadata = {
  title: "Snooker Club",
  description: "Snooker club management",
}

export const viewport: Viewport = { width: "device-width", initialScale: 1, themeColor: "#0a0d16" }

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="en">
      <body>
        {children}
        <Toaster position="bottom-right" richColors theme="dark" />
      </body>
    </html>
  )
}
