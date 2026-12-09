import { ApiRequestError, type ApiErrorPayload } from "../types/http";

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:8080";

interface RequestOptions extends RequestInit {
  accessToken?: string | null;
}

async function parseErrorPayload(response: Response): Promise<ApiErrorPayload> {
  try {
    const data = (await response.json()) as Partial<ApiErrorPayload>;
    return {
      status: response.status,
      title: data.title ?? response.statusText ?? "Request failed",
      detail: data.detail,
      traceId: data.traceId
    };
  } catch {
    return {
      status: response.status,
      title: response.statusText || "Unexpected server error"
    };
  }
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { accessToken, headers, ...rest } = options;
  const mergedHeaders = new Headers(headers);

  if (!mergedHeaders.has("Content-Type") && !(rest.body instanceof FormData)) {
    mergedHeaders.set("Content-Type", "application/json");
  }

  if (accessToken) {
    mergedHeaders.set("Authorization", `Bearer ${accessToken}`);
  }

  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...rest,
    headers: mergedHeaders,
    credentials: "include"
  });

  if (!response.ok) {
    const payload = await parseErrorPayload(response);
    throw new ApiRequestError(payload);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}
