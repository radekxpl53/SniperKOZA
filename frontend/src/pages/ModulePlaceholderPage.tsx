interface ModulePlaceholderPageProps {
  title: string;
  description: string;
  endpointPrefix: string;
}

export function ModulePlaceholderPage({
  title,
  description,
  endpointPrefix
}: ModulePlaceholderPageProps) {
  return (
    <section className="rounded-2xl border border-slate-200 bg-white p-6 shadow-xs dark:border-slate-800 dark:bg-slate-900">
      <span className="rounded-full bg-indigo-50 px-3 py-1 font-mono text-xs font-medium text-indigo-700 dark:bg-indigo-950/70 dark:text-indigo-300">
        {endpointPrefix}
      </span>
      <h1 className="mt-3 text-2xl font-bold tracking-tight">{title}</h1>
      <p className="mt-2 text-sm text-slate-600 dark:text-slate-400">{description}</p>
    </section>
  );
}
