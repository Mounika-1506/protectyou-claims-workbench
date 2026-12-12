export const BASE = import.meta.env.VITE_API_URL ?? "http://localhost:5030";

export class ApiError extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

// One place for timeouts, retry and error messages.
export async function request(path, { signal, headers, ...options } = {}) {
  const isRead = !options.method;
  for (let attempt = 0; ; attempt++) {
    const timeout = AbortSignal.timeout(15000);
    try {
      const res = await fetch(BASE + path, {
        ...options,
        headers,
        signal: signal ? AbortSignal.any([signal, timeout]) : timeout,
      });
      const body = await res.json().catch(() => null);
      if (!res.ok) throw new ApiError(res.status, body?.detail ?? body?.title ?? `Request failed (${res.status})`);
      return body;
    } catch (e) {
      if (signal?.aborted) throw e;
      const error = e instanceof ApiError ? e : new ApiError(0,
        timeout.aborted ? "The server took too long to respond." : "Cannot reach the server. Is the API running?");
      // Retry reads once for network or server errors. Never retry writes or 4xx.
      if (!isRead || attempt > 0 || (error.status > 0 && error.status < 500)) throw error;
    }
  }
}

export const sendJson = (path, method, body, headers = {}) =>
  request(path, { method, body: JSON.stringify(body), headers: { "Content-Type": "application/json", ...headers } });
