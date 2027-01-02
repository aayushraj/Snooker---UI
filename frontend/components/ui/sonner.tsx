"use client"

import { usePathname } from "next/navigation"
import { useTheme } from "next-themes"
import { Toaster as Sonner, ToasterProps } from "sonner"

const Toaster = ({ ...props }: ToasterProps) => {
  const { theme = "system" } = useTheme()
  // On the customer's phone the buttons are at the bottom, so messages come from the top.
  const onPhone = usePathname()?.startsWith("/table")

  return (
    <Sonner
      theme={theme as ToasterProps["theme"]}
      className="toaster group"
      style={
        {
          "--normal-bg": "var(--popover)",
          "--normal-text": "var(--popover-foreground)",
          "--normal-border": "var(--border)",
        } as React.CSSProperties
      }
      {...props}
      position={onPhone ? "top-center" : props.position}
    />
  )
}

export { Toaster }
