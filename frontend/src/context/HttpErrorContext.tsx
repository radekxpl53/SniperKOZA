import { createContext, useContext, useState, type ReactNode } from "react";
import type { ApiErrorPayload } from "../types/http";

interface HttpErrorContextValue {
  activeError: ApiErrorPayload | null;
  reportHttpError: (error: ApiErrorPayload) => void;
  clearHttpError: () => void;
}

const HttpErrorContext = createContext<HttpErrorContextValue | undefined>(undefined);

export function HttpErrorProvider({ children }: { children: ReactNode }) {
  const [activeError, setActiveError] = useState<ApiErrorPayload | null>(null);

  const reportHttpError = (error: ApiErrorPayload) => {
    setActiveError(error);
  };

  const clearHttpError = () => {
    setActiveError(null);
  };

  return (
    <HttpErrorContext.Provider value={{ activeError, reportHttpError, clearHttpError }}>
      {children}
    </HttpErrorContext.Provider>
  );
}

export function useHttpError(): HttpErrorContextValue {
  const context = useContext(HttpErrorContext);
  if (!context) {
    throw new Error("useHttpError must be used within HttpErrorProvider");
  }
  return context;
}
