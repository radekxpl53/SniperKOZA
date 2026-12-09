import { AlertTriangle, ArrowLeft, Lock, RefreshCw, ServerCrash, ShieldAlert } from "lucide-react";
import type { ComponentType } from "react";
import { useNavigate } from "react-router-dom";
import { ActionButton } from "../components/ui/ActionButton";
import { useHttpError } from "../context/HttpErrorContext";
import type { ApiErrorPayload } from "../types/http";

interface ErrorDescriptor {
  heading: string;
  description: string;
  icon: ComponentType<{ className?: string }>;
}

const ERROR_DESCRIPTORS: Record<number, ErrorDescriptor> = {
  401: {
    heading: "Unauthorized",
    description: "Your session is missing or expired. Sign in again to access this resource.",
    icon: Lock
  },
  403: {
    heading: "Access Forbidden",
    description: "Your account role does not have permission to perform this action.",
    icon: ShieldAlert
  },
  404: {
    heading: "Resource Not Found",
    description: "The requested squad, match, listing, or page could not be located.",
    icon: AlertTriangle
  },
  422: {
    heading: "Validation Error",
    description: "The server rejected the submitted payload due to invalid or missing fields.",
    icon: AlertTriangle
  },
  500: {
    heading: "Internal Server Error",
    description: "An unexpected backend failure occurred while processing your request.",
    icon: ServerCrash
  }
};

interface HttpErrorPageProps {
  error?: ApiErrorPayload;
}

export function HttpErrorPage({ error }: HttpErrorPageProps) {
  const navigate = useNavigate();
  const { clearHttpError } = useHttpError();

  const status = error?.status ?? 404;
  const descriptor = ERROR_DESCRIPTORS[status] ?? {
    heading: error?.title ?? "Unexpected HTTP Error",
    description: error?.detail ?? "An unexpected error occurred while communicating with the API.",
    icon: AlertTriangle
  };
  const Icon = descriptor.icon;

  const handleReturnHome = () => {
    clearHttpError();
    navigate("/");
  };

  return (
    <div className="mx-auto flex min-h-[60vh] max-w-xl flex-col items-center justify-center px-4 py-12 text-center">
      <div className="mb-5 flex h-16 w-16 items-center justify-center rounded-2xl bg-rose-100 text-rose-600 dark:bg-rose-950/70 dark:text-rose-400">
        <Icon className="h-8 w-8" />
      </div>
      <span className="mb-2 rounded-full bg-slate-200 px-3 py-1 font-mono text-xs font-semibold text-slate-700 dark:bg-slate-800 dark:text-slate-300">
        HTTP {status}
      </span>
      <h1 className="text-2xl font-bold tracking-tight text-slate-900 dark:text-slate-100">
        {error?.title || descriptor.heading}
      </h1>
      <p className="mt-2 text-sm text-slate-600 dark:text-slate-400">
        {error?.detail || descriptor.description}
      </p>
      {error?.traceId && (
        <p className="mt-4 rounded-lg border border-slate-200 bg-slate-100 px-3 py-1.5 font-mono text-xs text-slate-600 dark:border-slate-800 dark:bg-slate-900 dark:text-slate-400">
          Trace ID: {error.traceId}
        </p>
      )}
      <div className="mt-6 flex flex-wrap items-center justify-center gap-3">
        <ActionButton variant="secondary" onClick={handleReturnHome}>
          <ArrowLeft className="h-4 w-4" />
          Back to Overview
        </ActionButton>
        <ActionButton variant="primary" onClick={clearHttpError}>
          <RefreshCw className="h-4 w-4" />
          Dismiss Error
        </ActionButton>
      </div>
    </div>
  );
}
