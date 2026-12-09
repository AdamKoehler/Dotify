import { toast } from "sonner"

import { EmptyState } from "@/components/EmptyState"
import { Meter } from "@/components/Meter"
import { PageHeader } from "@/components/PageHeader"
import { Wordmark } from "@/components/Wordmark"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import {
  Card,
  CardContent,
  CardDescription,
  CardFooter,
  CardHeader,
  CardTitle,
} from "@/components/ui/card"
import { Input } from "@/components/ui/input"
import { Label } from "@/components/ui/label"
import { LinkButton } from "@/components/ui/link-button"
import { Separator } from "@/components/ui/separator"
import { Skeleton } from "@/components/ui/skeleton"

/**
 * The design system on one page. It exists so later UI work has somewhere to
 * check a primitive instead of inventing a one-off, and so the whole theme can
 * be reviewed in both modes without clicking through the app.
 */

function Section({
  title,
  note,
  children,
}: {
  title: string
  note?: string
  children: React.ReactNode
}) {
  return (
    <section className="flex flex-col gap-4">
      <div className="flex flex-col gap-1">
        <h2 className="text-2xl font-black uppercase tracking-tighter">{title}</h2>
        {note ? <p className="text-sm text-muted-foreground">{note}</p> : null}
      </div>
      {children}
      <Separator className="mt-4" />
    </section>
  )
}

function Swatch({ name, className }: { name: string; className: string }) {
  return (
    <div className="flex flex-col gap-2">
      <div className={`h-20 border-[3px] border-border shadow-brut ${className}`} />
      <span className="label-data text-[0.65rem]">{name}</span>
    </div>
  )
}

function StyleguidePage() {
  return (
    <div className="flex flex-col gap-10">
      <PageHeader
        eyebrow="Reference"
        title="Styleguide"
        actions={<Badge stamp>Neo-brutalism</Badge>}
      />

      <Section
        title="Palette"
        note="Volt is the hero and the only accent used for primary actions. Alarm and go are semantic only."
      >
        <div className="grid grid-cols-2 gap-4 sm:grid-cols-4 lg:grid-cols-7">
          <Swatch name="paper" className="bg-paper" />
          <Swatch name="ink" className="bg-ink" />
          <Swatch name="volt" className="bg-volt" />
          <Swatch name="cyan" className="bg-cyan" />
          <Swatch name="punch" className="bg-punch" />
          <Swatch name="alarm" className="bg-alarm" />
          <Swatch name="go" className="bg-go" />
        </div>
      </Section>

      <Section
        title="Type"
        note="One family, three roles: display is 900 uppercase tight, body is 400 sentence case, data labels are 500 uppercase wide."
      >
        <div className="flex flex-col gap-3">
          <p className="text-5xl font-black uppercase tracking-tighter">
            Display 900
          </p>
          <p className="text-base">
            Body copy sits at weight 400 in sentence case, because a whole
            paragraph in uppercase is unreadable no matter how on-theme it is.
          </p>
          <p className="label-data text-xs">Data label · 03 · 4:17 · 1959</p>
        </div>
      </Section>

      <Section
        title="Depth"
        note="Hard offset, zero blur. The shadow colour flips in night mode so the offsets stay visible."
      >
        <div className="flex flex-wrap items-end gap-6">
          {(["shadow-brut-sm", "shadow-brut", "shadow-brut-lg", "shadow-brut-xl"] as const).map(
            (shadow) => (
              <div key={shadow} className="flex flex-col gap-2">
                <div
                  className={`flex h-20 w-28 items-center justify-center border-[3px] border-border bg-card ${shadow}`}
                />
                <span className="label-data text-[0.65rem]">{shadow}</span>
              </div>
            )
          )}
        </div>
      </Section>

      <Section
        title="Buttons"
        note="Hover lifts, press sinks. The transform and the shadow change together."
      >
        <div className="flex flex-wrap gap-3">
          <Button>Default</Button>
          <Button variant="secondary">Secondary</Button>
          <Button variant="accent">Accent</Button>
          <Button variant="outline">Outline</Button>
          <Button variant="destructive">Destructive</Button>
          <Button variant="ghost">Ghost</Button>
          <Button variant="link">Link</Button>
          <Button disabled>Disabled</Button>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Button size="xs">XS</Button>
          <Button size="sm">SM</Button>
          <Button size="default">Default</Button>
          <Button size="lg">LG</Button>
          <LinkButton to="/styleguide" variant="outline">
            Link button
          </LinkButton>
        </div>
      </Section>

      <Section title="Form controls" note="Inputs are inset — cut into the page, not sitting on it.">
        <div className="grid gap-4 sm:grid-cols-2">
          <div className="flex flex-col gap-2">
            <Label htmlFor="sg-text">Username</Label>
            <Input id="sg-text" placeholder="miles" />
          </div>
          <div className="flex flex-col gap-2">
            <Label htmlFor="sg-invalid">Invalid</Label>
            <Input id="sg-invalid" aria-invalid defaultValue="nope" />
            <p className="text-sm font-bold text-destructive">That username is taken.</p>
          </div>
        </div>
      </Section>

      <Section title="Badges and stamps" note="Stamps rotate; inline status badges stay square to the grid.">
        <div className="flex flex-wrap items-center gap-3">
          <Badge>Volt</Badge>
          <Badge variant="cyan">Cyan</Badge>
          <Badge variant="punch">Punch</Badge>
          <Badge variant="alarm">Alarm</Badge>
          <Badge variant="go">Go</Badge>
          <Badge variant="outline">Outline</Badge>
          <Badge stamp variant="punch">
            1959
          </Badge>
        </div>
      </Section>

      <Section title="Alerts">
        <div className="flex flex-col gap-3">
          {(
            [
              ["default", "Heads up", "A neutral message on the card surface."],
              ["info", "Link sent", "If that address has an account, a reset link is on its way."],
              ["warning", "Confirm your email", "We sent a link to your address."],
              ["destructive", "Account locked", "Too many failed attempts. Try again in 15 minutes."],
              ["success", "Email confirmed", "Your address is confirmed."],
            ] as const
          ).map(([variant, title, body]) => (
            <Alert key={variant} variant={variant}>
              <div>
                <AlertTitle>{title}</AlertTitle>
                <AlertDescription>{body}</AlertDescription>
              </div>
            </Alert>
          ))}
        </div>
      </Section>

      <Section title="Toasts" note="Themed by hand; 401s never toast because the redirect handles them.">
        <div className="flex flex-wrap gap-3">
          <Button variant="outline" onClick={() => toast("Plain toast")}>
            Plain
          </Button>
          <Button variant="outline" onClick={() => toast.success("Saved")}>
            Success
          </Button>
          <Button variant="outline" onClick={() => toast.error("Something went wrong")}>
            Error
          </Button>
          <Button variant="outline" onClick={() => toast.warning("Check your email")}>
            Warning
          </Button>
        </div>
      </Section>

      <Section title="Cards">
        <div className="grid gap-6 sm:grid-cols-2">
          <Card>
            <CardHeader>
              <CardTitle>Kind of Blue</CardTitle>
              <CardDescription>Miles Davis · 1959</CardDescription>
            </CardHeader>
            <CardContent className="flex flex-col gap-2">
              {["So What", "Freddie Freeloader", "Blue in Green"].map((track, index) => (
                <div key={track} className="flex items-baseline gap-3">
                  <span className="label-data w-6 text-xs text-muted-foreground">
                    {String(index + 1).padStart(2, "0")}
                  </span>
                  <span className="flex-1 text-sm">{track}</span>
                  <span className="label-data text-xs text-muted-foreground">4:17</span>
                </div>
              ))}
            </CardContent>
            <CardFooter>
              <Button size="sm">Play</Button>
              <Button size="sm" variant="outline">
                Queue
              </Button>
            </CardFooter>
          </Card>

          <div className="flex flex-col gap-6">
            <Card>
              <CardHeader>
                <CardTitle>Loading</CardTitle>
              </CardHeader>
              <CardContent className="flex flex-col gap-3">
                <Skeleton className="h-6 w-2/3" />
                <Skeleton className="h-6 w-1/2" />
                <Skeleton className="h-24 w-full" />
              </CardContent>
            </Card>

            <div className="flex items-center gap-4 border-[3px] border-border bg-card p-4 shadow-brut">
              <Meter className="h-8 text-foreground" animate />
              <div className="flex flex-col">
                <span className="label-data text-[0.65rem] text-muted-foreground">
                  Signature motif
                </span>
                <span className="text-sm">Wordmark, nav marker, loading state</span>
              </div>
            </div>
          </div>
        </div>
      </Section>

      <Section title="Empty state">
        <EmptyState
          title="No music yet"
          body="Albums appear here once audio has been uploaded."
          action={<Button>Upload music</Button>}
        />
      </Section>

      <Section title="Identity">
        <div className="flex flex-wrap items-center gap-8">
          <Wordmark />
          <span className="label-data text-[0.65rem] text-muted-foreground">
            Pixel art drops into the same grid later — radius is 0 everywhere
          </span>
        </div>
      </Section>
    </div>
  )
}

export { StyleguidePage }
