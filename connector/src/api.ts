// Calls the TravelPromo server with the agency member's personal access key.
import { openAsBlob } from 'node:fs';
import path from 'node:path';
import { UserError } from './files.js';

export type Access = {
  agencyName: string;
  personName: string;
  role: 'Owner' | 'Editor' | 'Reviewer';
  keyName: string | null;
  canCreateDrafts: boolean;
  canSchedule: boolean;
  canPublish: boolean;
};

type Problem = { title?: string; detail?: string; errors?: Record<string, string[]> };

export class TravelPromo {
  private readonly base: string;

  constructor(url: string, private readonly key: string) {
    this.base = url.replace(/\/+$/, '').replace(/\/api$/, '');
  }

  /** Where the server is (for messages). */
  get address() {
    return this.base;
  }

  async get<T>(route: string, query?: Record<string, string | number | boolean | undefined | null>): Promise<T> {
    const url = new URL(`${this.base}/api${route}`);
    for (const [k, v] of Object.entries(query ?? {})) if (v !== undefined && v !== null && v !== '') url.searchParams.set(k, String(v));
    // Reads are safe to repeat: retry a dropped connection twice.
    return this.send<T>(url, { method: 'GET' }, 2);
  }

  async send<T>(url: URL | string, init: RequestInit, retries = 0): Promise<T> {
    const target = typeof url === 'string' ? new URL(`${this.base}/api${url}`) : url;
    let response: Response;
    for (let attempt = 0; ; attempt++) {
      try {
        response = await fetch(target, {
          ...init,
          headers: { authorization: `Bearer ${this.key}`, accept: 'application/json', ...(init.headers ?? {}) },
          signal: AbortSignal.timeout(init.method === 'GET' ? 30_000 : 15 * 60_000),
        });
        break;
      } catch (error) {
        if (attempt >= retries) {
          throw new UserError(`Couldn't reach TravelPromo at ${this.base} (${(error as Error).message}). Is it running, and is TRAVELPROMO_URL right?`);
        }
        await new Promise((r) => setTimeout(r, 1000 * (attempt + 1)));
      }
    }
    if (response.status === 204) return undefined as T;
    const text = await response.text();
    if (!response.ok) throw new UserError(this.describe(response.status, text));
    return (text ? JSON.parse(text) : undefined) as T;
  }

  post<T>(route: string, body?: unknown) {
    return this.send<T>(route, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body), headers: { 'content-type': 'application/json' } });
  }

  put<T>(route: string, body: unknown) {
    return this.send<T>(route, { method: 'PUT', body: JSON.stringify(body), headers: { 'content-type': 'application/json' } });
  }

  /** Multipart upload streamed from disk (no copy in memory). */
  async upload<T>(route: string, file: string, fields: Record<string, string | undefined>): Promise<T> {
    const form = new FormData();
    form.set('file', await openAsBlob(file), path.basename(file));
    for (const [k, v] of Object.entries(fields)) if (v) form.set(k, v);
    return this.send<T>(route, { method: 'POST', body: form });
  }

  private describe(status: number, text: string): string {
    let problem: Problem = {};
    try {
      problem = JSON.parse(text) as Problem;
    } catch {
      // not JSON
    }
    const fieldErrors = Object.values(problem.errors ?? {}).flat();
    const detail = fieldErrors.length ? fieldErrors.join(' ') : problem.detail ?? problem.title ?? text.slice(0, 300);
    switch (status) {
      case 401:
        return 'TravelPromo refused the access key: it was revoked, has expired or was typed wrong. Create a new one in Settings → Connected tools.';
      case 403:
        return `Not allowed: ${detail || 'this access key or your role doesn\'t allow that.'}`;
      case 404:
        return `Not found: ${detail || 'it may have been deleted.'}`;
      case 429:
        return 'Too many requests for this access key. Wait a minute, then try again.';
      default:
        return detail ? `${detail}` : `TravelPromo answered ${status}.`;
    }
  }
}
