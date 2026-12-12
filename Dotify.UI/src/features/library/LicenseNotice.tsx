import { cn } from "@/lib/utils"

type License = {
  license: string | null
  licenseUrl: string | null
  attribution: string | null
  sourceUrl: string | null
}

function External({ href, children }: { href: string; children: React.ReactNode }) {
  return (
    <a
      href={href}
      target="_blank"
      rel="noreferrer"
      className="underline underline-offset-4 hover:text-foreground"
    >
      {children}
    </a>
  )
}

/**
 * CC-BY and its variants oblige credit, so this is a license requirement rather
 * than a presentation choice: an imported release with no visible attribution
 * is a violation.
 *
 * Renders nothing when there is nothing to credit. Hand-uploaded audio has no
 * license metadata at all, and an empty bordered box is worse than no box.
 *
 * A licenseUrl with no derived identifier reads as "license terms" rather than
 * naming a license, because the server returns null for any deed it does not
 * recognize and guessing here would make a claim the data does not support.
 */
function LicenseNotice({ album, className }: { album: License; className?: string }) {
  const { license, licenseUrl, attribution, sourceUrl } = album

  if (!license && !attribution && !licenseUrl && !sourceUrl) {
    return null
  }

  return (
    <div
      className={cn(
        "border-[3px] border-border bg-card px-4 py-3 shadow-brut",
        className
      )}
    >
      <p className="label-data text-[0.65rem] text-muted-foreground">License</p>
      <p className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-sm">
        {attribution ? <span className="font-medium">{attribution}</span> : null}

        {licenseUrl ? (
          <External href={licenseUrl}>{license ?? "License terms"}</External>
        ) : license ? (
          <span>{license}</span>
        ) : null}

        {sourceUrl ? (
          <>
            <span aria-hidden className="text-muted-foreground">
              ·
            </span>
            <External href={sourceUrl}>Source</External>
          </>
        ) : null}
      </p>
    </div>
  )
}

export { LicenseNotice }
