import { useCallback, useRef, useState } from "react";
import { ApiRequestError } from "../types/http";
import { useHttpError } from "../context/HttpErrorContext";

interface UseAsyncActionOptions {
  forwardHttpError?: boolean;
}

export function useAsyncAction<TArgs extends unknown[], TResult>(
  action: (...args: TArgs) => Promise<TResult>,
  options: UseAsyncActionOptions = {}
) {
  const [isPending, setIsPending] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const lockRef = useRef(false);
  const { reportHttpError } = useHttpError();

  const execute = useCallback(
    async (...args: TArgs): Promise<TResult | undefined> => {
      if (lockRef.current) {
        return undefined;
      }

      lockRef.current = true;
      setIsPending(true);
      setErrorMessage(null);

      try {
        return await action(...args);
      } catch (error) {
        if (error instanceof ApiRequestError) {
          if (options.forwardHttpError) {
            reportHttpError({
              status: error.status,
              title: error.title,
              detail: error.detail,
              traceId: error.traceId
            });
          }
          setErrorMessage(error.detail ?? error.title);
        } else if (error instanceof Error) {
          setErrorMessage(error.message);
        } else {
          setErrorMessage("Unexpected error occurred.");
        }
        return undefined;
      } finally {
        lockRef.current = false;
        setIsPending(false);
      }
    },
    [action, options.forwardHttpError, reportHttpError]
  );

  return { isPending, errorMessage, execute };
}
