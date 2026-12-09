export type HttpErrorStatus = 401 | 403 | 404 | 422 | 500;

export interface ApiErrorPayload {
  status: number;
  title: string;
  detail?: string;
  traceId?: string;
}

export class ApiRequestError extends Error {
  public readonly status: number;
  public readonly title: string;
  public readonly detail?: string;
  public readonly traceId?: string;

  constructor(payload: ApiErrorPayload) {
    super(payload.detail ?? payload.title);
    this.name = "ApiRequestError";
    this.status = payload.status;
    this.title = payload.title;
    this.detail = payload.detail;
    this.traceId = payload.traceId;
  }
}
