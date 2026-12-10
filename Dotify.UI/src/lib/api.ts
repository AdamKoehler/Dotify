/**
 * The one way the SPA talks to the API.
 *
 * Two things every call has to get right, both of them server contracts:
 *
 *  - Non-GET requests need an antiforgery token echoed in `X-XSRF-TOKEN`, or
 *    the `/api` group's endpoint filter returns 403 `csrf_failed`.
 *  - Failures arrive as ProblemDetails with a stable `code` in the extensions.
 *    Branch on that code, never on the prose in `detail`.
 */

const API_BASE = "/api"

export type FieldErrors = Record<string, string[]>

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly fields?: FieldErrors

  constructor(status: number, code: string, detail: string, fields?: FieldErrors) {
    super(detail)
    this.name = "ApiError"
    this.status = status
    this.code = code
    this.fields = fields
  }

  /** Field errors for one form control, if the server reported any. */
  fieldError(field: string): string | undefined {
    return this.fields?.[field]?.[0]
  }
}

/**
 * Request tokens are bound to the authenticated identity, so a token minted
 * before login is rejected after it. Caching one and refetching on rejection
 * beats a round trip per mutation.
 */
let csrfToken: string | null = null

export function forgetCsrfToken(): void {
  csrfToken = null
}

async function getCsrfToken(): Promise<string> {
  if (csrfToken) return csrfToken

  const resp = await fetch(`${API_BASE}/auth/csrf`, { credentials: "same-origin" })
  if (!resp.ok) {
    throw new ApiError(resp.status, "csrf_unavailable", "Could not reach the server.")
  }

  const body = (await resp.json()) as { token: string }
  csrfToken = body.token
  return body.token
}

async function toApiError(resp: Response): Promise<ApiError> {
  let code = "unknown"
  let detail = resp.statusText || "Something went wrong."
  let fields: FieldErrors | undefined

  try {
    const problem = await resp.json()
    if (typeof problem?.code === "string") code = problem.code
    if (typeof problem?.detail === "string") detail = problem.detail
    if (problem?.errors && typeof problem.errors === "object") {
      fields = problem.errors as FieldErrors
    }
  } catch {
    // A non-JSON body (a proxy error page, say) leaves the defaults in place.
  }

  return new ApiError(resp.status, code, detail, fields)
}

type RequestOptions = {
  method?: "GET" | "POST" | "PUT" | "PATCH" | "DELETE"
  body?: unknown
  signal?: AbortSignal
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  const method = options.method ?? "GET"
  const headers: Record<string, string> = {}

  // FormData carries its own content type including the multipart boundary, and
  // setting it by hand produces a boundary-less header the server cannot parse.
  const isFormData = options.body instanceof FormData

  if (options.body !== undefined && !isFormData) {
    headers["Content-Type"] = "application/json"
  }

  if (method !== "GET") {
    headers["X-XSRF-TOKEN"] = await getCsrfToken()
  }

  let body: BodyInit | undefined
  if (options.body === undefined) {
    body = undefined
  } else if (isFormData) {
    body = options.body as FormData
  } else {
    body = JSON.stringify(options.body)
  }

  return fetch(`${API_BASE}${path}`, {
    method,
    headers,
    credentials: "same-origin",
    signal: options.signal,
    body,
  })
}

export async function api<T = void>(
  path: string,
  options: RequestOptions = {}
): Promise<T> {
  let resp = await send(path, options)

  // One retry on a rejected token: the identity changed under us (login,
  // logout, or a reset that rotated the security stamp), so the cached token
  // belongs to a principal that no longer matches.
  if (resp.status === 403) {
    const error = await toApiError(resp.clone())
    if (error.code === "csrf_failed") {
      forgetCsrfToken()
      resp = await send(path, options)
    }
  }

  if (!resp.ok) {
    throw await toApiError(resp)
  }

  if (resp.status === 204) {
    return undefined as T
  }

  return (await resp.json()) as T
}
