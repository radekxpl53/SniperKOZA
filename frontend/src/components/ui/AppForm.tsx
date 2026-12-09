import type { FormHTMLAttributes, ReactNode } from "react";

interface AppFormProps extends FormHTMLAttributes<HTMLFormElement> {
  children: ReactNode;
}

export function AppForm({ children, ...rest }: AppFormProps) {
  return (
    <form {...rest} noValidate>
      {children}
    </form>
  );
}
