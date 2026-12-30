import { Loader2 } from "lucide-react";
import type { ButtonHTMLAttributes, ReactNode } from "react";

interface ActionButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  isPending?: boolean;
  pendingLabel?: string;
  variant?: "primary" | "secondary" | "danger" | "amber";
  children: ReactNode;
}

const VARIANT_CLASSES: Record<NonNullable<ActionButtonProps["variant"]>, string> = {
  primary:
    "bg-indigo-600 text-white hover:bg-indigo-500 disabled:bg-indigo-400 dark:bg-indigo-500 dark:hover:bg-indigo-400",
  amber:
    "bg-[#e0a243] font-bold text-[#0b0e13] hover:bg-[#e9b35d] disabled:opacity-50",
  secondary:
    "border border-slate-300 bg-white text-slate-800 hover:bg-slate-100 disabled:opacity-60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100 dark:hover:bg-slate-800",
  danger:
    "bg-rose-600 text-white hover:bg-rose-500 disabled:bg-rose-400 dark:bg-rose-500 dark:hover:bg-rose-400"
};

export function ActionButton({
  isPending = false,
  pendingLabel = "Processing...",
  variant = "primary",
  disabled,
  className = "",
  children,
  ...rest
}: ActionButtonProps) {
  return (
    <button
      {...rest}
      disabled={Boolean(disabled) || isPending}
      aria-busy={isPending}
      className={`inline-flex items-center justify-center gap-2 rounded-lg px-4 py-2 text-sm font-medium transition-colors disabled:cursor-not-allowed ${VARIANT_CLASSES[variant]} ${className}`}
    >
      {isPending && <Loader2 className="h-4 w-4 animate-spin" />}
      <span>{isPending ? pendingLabel : children}</span>
    </button>
  );
}
