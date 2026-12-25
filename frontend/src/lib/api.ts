import type { AuthTokenResponse } from '../types/api';

const STORAGE_KEY = 'pulsewatch_auth_v1';

export function getStoredAuth(): AuthTokenResponse | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    return raw ? (JSON.parse(raw) as AuthTokenResponse) : null;
  } catch {
    return null;
  }
}

export function setStoredAuth(auth: AuthTokenResponse | null) {
  if (!auth) {
    localStorage.removeItem(STORAGE_KEY);
  } else {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(auth));
  }
}

export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

async function parseErrorMessage(response: Response): Promise<string> {
  try {
    const data = await response.json();
    if (data?.errors && typeof data.errors === 'object') {
      const firstKey = Object.keys(data.errors)[0];
      if (firstKey && Array.isArray(data.errors[firstKey]) && data.errors[firstKey].length > 0) {
        return data.errors[firstKey][0];
      }
    }
    return data?.detail || data?.title || `Request failed (${response.status})`;
  } catch {
    return `Request failed (${response.status})`;
  }
}

let refreshPromise: Promise<AuthTokenResponse | null> | null = null;

async function tryRefreshTokens(): Promise<AuthTokenResponse | null> {
  if (refreshPromise) return refreshPromise;

  refreshPromise = (async () => {
    const current = getStoredAuth();
    if (!current?.refreshToken) return null;

    try {
      const res = await fetch('/api/v1/auth/refresh', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken: current.refreshToken }),
      });

      if (!res.ok) {
        setStoredAuth(null);
        return null;
      }

      const next = (await res.json()) as AuthTokenResponse;
      setStoredAuth(next);
      return next;
    } catch {
      return null;
    } finally {
      refreshPromise = null;
    }
  })();

  return refreshPromise;
}

export async function apiRequest<T>(
  path: string,
  options: RequestInit & { skipAuth?: boolean } = {}
): Promise<T> {
  const { skipAuth, headers, ...rest } = options;
  const auth = skipAuth ? null : getStoredAuth();

  const buildHeaders = (token?: string): HeadersInit => ({
    ...(rest.body ? { 'Content-Type': 'application/json' } : {}),
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...(headers || {}),
  });

  let response = await fetch(path, {
    ...rest,
    headers: buildHeaders(auth?.accessToken),
  });

  if (response.status === 401 && !skipAuth && auth?.refreshToken) {
    const refreshed = await tryRefreshTokens();
    if (refreshed?.accessToken) {
      response = await fetch(path, {
        ...rest,
        headers: buildHeaders(refreshed.accessToken),
      });
    }
  }

  if (!response.ok) {
    throw new ApiError(response.status, await parseErrorMessage(response));
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  return text ? (JSON.parse(text) as T) : (undefined as T);
}

export async function downloadPdfFile(path: string, fallbackFileName: string, skipAuth = false): Promise<void> {
  const auth = skipAuth ? null : getStoredAuth();
  const res = await fetch(path, {
    headers: auth?.accessToken ? { Authorization: `Bearer ${auth.accessToken}` } : {},
  });

  if (!res.ok) {
    throw new ApiError(res.status, await parseErrorMessage(res));
  }

  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fallbackFileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}
