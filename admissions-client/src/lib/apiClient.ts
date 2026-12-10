const TOKEN_KEY = 'admissions_jwt_token';

const BASE_URL = (import.meta.env.VITE_API_BASE_URL as string | undefined) || '/api';

export class ApiClientError extends Error {
  statusCode: number;
  errorCode: string;

  constructor(statusCode: number, message: string, errorCode = 'api_error') {
    super(message);
    this.statusCode = statusCode;
    this.errorCode = errorCode;
  }
}

export function getStoredToken(): string | null {
  return localStorage.getItem(TOKEN_KEY);
}

export function setStoredToken(token: string | null): void {
  if (token) localStorage.setItem(TOKEN_KEY, token);
  else localStorage.removeItem(TOKEN_KEY);
}

function buildUrl(path: string, params?: Record<string, string | number | boolean | undefined | null>): string {
  const cleanPath = path.startsWith('/') ? path : `/${path}`;
  const full = `${BASE_URL.replace(/\/$/, '')}${cleanPath}`;
  if (!params) return full;

  const search = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== null && v !== '') {
      search.set(k, String(v));
    }
  }
  const qs = search.toString();
  return qs ? `${full}?${qs}` : full;
}

async function request<T>(
  method: string,
  path: string,
  body?: unknown,
  params?: Record<string, string | number | boolean | undefined | null>
): Promise<T> {
  const headers: Record<string, string> = {};
  const token = getStoredToken();
  if (token) {
    headers['Authorization'] = `Bearer ${token}`;
  }

  let payload: BodyInit | undefined;
  if (body instanceof FormData) {
    payload = body;
  } else if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
    payload = JSON.stringify(body);
  }

  const response = await fetch(buildUrl(path, params), {
    method,
    headers,
    body: payload,
  });

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  let parsed: unknown = null;
  if (text) {
    try {
      parsed = JSON.parse(text);
    } catch {
      parsed = null;
    }
  }

  if (!response.ok) {
    const errObj = parsed as { message?: string; title?: string; errorCode?: string; errors?: Record<string, string[]> } | null;
    let message = errObj?.message || errObj?.title || `Ошибка сервера (${response.status})`;
    if (errObj?.errors) {
      const firstErrors = Object.values(errObj.errors).flat();
      if (firstErrors.length > 0) message = firstErrors.join(' ');
    }
    throw new ApiClientError(response.status, message, errObj?.errorCode || 'http_error');
  }

  return parsed as T;
}

export const apiClient = {
  get: <T>(path: string, params?: Record<string, string | number | boolean | undefined | null>) =>
    request<T>('GET', path, undefined, params),
  post: <T>(path: string, body?: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body?: unknown) => request<T>('PUT', path, body),
  patch: <T>(path: string, body?: unknown) => request<T>('PATCH', path, body),
  delete: <T>(path: string) => request<T>('DELETE', path),
  async getBlob(path: string): Promise<{ blob: Blob; contentType: string }> {
    const headers: Record<string, string> = {};
    const token = getStoredToken();
    if (token) headers['Authorization'] = `Bearer ${token}`;

    const response = await fetch(buildUrl(path), { headers });
    if (!response.ok) {
      throw new ApiClientError(response.status, 'Не удалось загрузить файл документа.');
    }
    const blob = await response.blob();
    return { blob, contentType: response.headers.get('Content-Type') || blob.type };
  },
};
