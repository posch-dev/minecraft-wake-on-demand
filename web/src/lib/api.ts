// error with the HTTP status, body text as message; saved = field ids a stopped settings save did write
export class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
    public saved: string[] = [],
    public field?: string,
  ) {
    super(message);
  }
}

let csrf: string | undefined;
let unauthorized = () => {};

export const setCsrf = (token: string | undefined) => (csrf = token);

export const onUnauthorized = (f: () => void) => (unauthorized = f);

async function send(method: string, path: string, body?: unknown): Promise<Response> {
  const headers: Record<string, string> = {};
  const raw = body instanceof Blob;
  if (body !== undefined && !raw) headers["Content-Type"] = "application/json";
  if (method !== "GET" && csrf) headers["X-CSRF-Token"] = csrf;
  const res = await fetch("/api" + path, { method, headers, body: body === undefined || raw ? (body as Blob | undefined) : JSON.stringify(body) });
  if (res.status === 401) unauthorized();
  if (!res.ok) {
    const text = await res.text();
    if (!res.headers.get("Content-Type")?.startsWith("application/json")) throw new ApiError(res.status, text, [], res.headers.get("X-Error-Field") || undefined);
    const { error, saved } = JSON.parse(text) as { error?: string; saved?: string[] };
    throw new ApiError(res.status, error ?? text, saved, res.headers.get("X-Error-Field") || undefined);
  }
  return res;
}

// the world list asked twice at once is one request, any write drops them so a reload after it never gets an older answer
const flying = new Map<string, Promise<unknown>>();

async function load<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await send(method, path, body);
  // 204, or a 202 without body
  const text = await res.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  // only the world list, the one the pages ask for together
  if (method === "GET" && path === "/worlds") {
    const same = flying.get(path) as Promise<T> | undefined;
    if (same) return same;
    const p = load<T>(method, path).finally(() => flying.get(path) === p && flying.delete(path));
    flying.set(path, p);
    return p;
  }
  flying.clear();
  return load<T>(method, path, body).finally(() => flying.clear());
}

export const api = {
  get: <T>(path: string) => request<T>("GET", path),
  post: <T>(path: string, body?: unknown) => request<T>("POST", path, body),
  upload: <T>(path: string, file: Blob) => request<T>("POST", path, file),
  put: <T>(path: string, body?: unknown) => request<T>("PUT", path, body),
  del: <T>(path: string) => request<T>("DELETE", path),
  file: async (method: "GET" | "POST", path: string, body?: unknown) => {
    const res = await send(method, path, body);
    return { blob: await res.blob(), name: /filename="([^"]+)"/.exec(res.headers.get("Content-Disposition") ?? "")?.[1] ?? "mcwod.log" };
  },
};
