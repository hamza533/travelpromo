// Browser-side API access. Everything goes through same-origin route handlers:
// /api/backend/* (proxied to the .NET API with the session token) and /api/auth/*.

type ProblemDetails = {
  status?: number;
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
  /** Machine-readable reason, e.g. "storage_full". */
  code?: string;
};

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    /** Field errors keyed by camelCase property name (from FluentValidation). */
    readonly fieldErrors: Record<string, string[]> = {},
    readonly code?: string,
  ) {
    super(message);
  }

  static fromProblem(status: number, problem: ProblemDetails | undefined): ApiError {
    // The API writes `detail` for customers; a field error is the most useful line when there is one.
    const firstFieldError = Object.values(problem?.errors ?? {}).flat()[0];
    const message = firstFieldError ?? problem?.detail ?? friendlyStatus(status);
    return new ApiError(status, message, problem?.errors ?? {}, problem?.code);
  }
}

/** Plain-language fallback when a response carries no message (never a status code or a title). */
function friendlyStatus(status: number): string {
  if (status === 0) return 'We can’t reach the service. Check your connection and try again.';
  if (status === 400 || status === 422) return 'Some of the information wasn’t valid. Please check it and try again.';
  if (status === 401) return 'Your session has ended. Please sign in again.';
  if (status === 403) return 'Your role doesn’t allow this. Ask your team owner.';
  if (status === 404) return 'We couldn’t find what you were looking for. It may have been deleted.';
  if (status === 409) return 'This can’t be done right now. Reload the page and try again.';
  if (status === 413) return 'That file is too large.';
  if (status === 429) return 'Too many requests at once. Please wait a moment and try again.';
  return 'Something went wrong on our side. Please try again.';
}

/** The agency is out of storage — show the storage meter / cleanup hint instead of a generic error. */
export const isStorageFull = (error: unknown) => error instanceof ApiError && error.code === 'storage_full';

type RequestOptions = { method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'; body?: unknown };

async function request<T>(url: string, { method = 'GET', body }: RequestOptions = {}): Promise<T> {
  // FormData (file uploads) sets its own multipart Content-Type with the boundary.
  const isForm = body instanceof FormData;
  const response = await fetch(url, {
    method,
    headers: body === undefined || isForm ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
  });

  const text = await response.text();
  let data: unknown;
  try {
    data = text ? JSON.parse(text) : undefined;
  } catch {
    data = undefined;
  }

  if (!response.ok) throw ApiError.fromProblem(response.status, data as ProblemDetails | undefined);
  return data as T;
}

/** Calls the .NET API (path relative to its /api root, e.g. "/campaigns"). */
export function api<T>(path: string, options?: RequestOptions): Promise<T> {
  return request<T>(`/api/backend${path}`, options).catch((error: unknown) => {
    // Session expired mid-use: send the user to log in and come back.
    if (error instanceof ApiError && error.status === 401 && typeof window !== 'undefined') {
      const next = encodeURIComponent(`${window.location.pathname}${window.location.search}`);
      // A full reload (not router.push) is intended: it drops every cached query of the old session.
      // eslint-disable-next-line @next/next/no-location-assign-relative-destination
      window.location.assign(`/login?next=${next}`);
    }
    throw error;
  });
}

/**
 * Multipart upload with progress (fetch can't report upload progress, XHR can).
 * `onProgress` receives 0..1. Errors are ApiErrors like `api()`'s.
 */
export async function uploadWithProgress<T>(path: string, form: FormData, onProgress: (fraction: number) => void, signal?: AbortSignal): Promise<T> {
  // Hosted on Vercel, the app's proxy takes at most 4.5 MB per request: the API hands out a short-lived
  // upload pass and the file goes straight to it. No pass (local development): upload through the proxy.
  const direct = await api<{ pass: string | null; url: string | null }>('/uploads/pass', { method: 'POST' });
  const target = direct.pass && direct.url ? `${direct.url}${path}` : `/api/backend${path}`;
  return new Promise<T>((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    xhr.open('POST', target);
    if (direct.pass && direct.url) xhr.setRequestHeader('X-Upload-Pass', direct.pass);
    xhr.responseType = 'text';
    xhr.upload.onprogress = (e) => e.lengthComputable && onProgress(e.loaded / e.total);
    xhr.onload = () => {
      let data: unknown;
      try {
        data = xhr.responseText ? JSON.parse(xhr.responseText) : undefined;
      } catch {
        data = undefined;
      }
      if (xhr.status >= 200 && xhr.status < 300) resolve(data as T);
      else reject(ApiError.fromProblem(xhr.status, data as ProblemDetails | undefined));
    };
    xhr.onerror = () => reject(new ApiError(0, 'Upload failed. Check your connection and try again.'));
    xhr.onabort = () => reject(new ApiError(0, 'Upload cancelled.'));
    signal?.addEventListener('abort', () => xhr.abort(), { once: true });
    xhr.send(form);
  });
}

/** Calls the Next.js auth route handlers (login/register/logout/session). */
export function authApi<T>(path: string, options?: RequestOptions): Promise<T> {
  return request<T>(`/api/auth${path}`, options);
}

/** Copies server-side field errors onto a react-hook-form instance; returns true if any matched. */
export function applyFieldErrors<TField extends string>(
  error: unknown,
  setError: (name: TField, error: { type: string; message: string }) => void,
  fields: readonly TField[],
): boolean {
  if (!(error instanceof ApiError)) return false;
  let matched = false;
  for (const [key, messages] of Object.entries(error.fieldErrors)) {
    const field = fields.find((f) => f.toLowerCase() === key.toLowerCase());
    if (field && messages[0]) {
      setError(field, { type: 'server', message: messages[0] });
      matched = true;
    }
  }
  return matched;
}

/**
 * Full-page navigation for session changes (login, register, logout). The client router may have
 * cached the pre-login redirect for a page, and a fresh document is the clean way to drop it
 * together with every query from the previous session.
 */
export function navigateAfterSessionChange(path: string): void {
  window.location.assign(path);
}

/**
 * The message to show for any failure. API errors carry customer-facing text; anything else (a
 * dropped connection, a browser exception) gets a plain fallback instead of its raw message.
 */
export const errorMessage = (error: unknown) =>
  error instanceof ApiError ? error.message : 'Something went wrong. Check your connection and try again.';
