import { useEffect, useRef, useState } from 'react';
import type { ToastItem, ToastVariant } from '../types';

interface ToastStackProps {
  toasts: ToastItem[];
  onDismiss: (id: string) => void;
  suppressed: boolean;
}

const variantStyles: Record<ToastVariant, string> = {
  info: 'border-sky-400/35 bg-zinc-950/85 text-sky-300',
  success: 'border-emerald-400/35 bg-zinc-950/85 text-emerald-300',
  warning: 'border-amber-400/35 bg-zinc-950/85 text-amber-300',
  error: 'border-rose-400/35 bg-zinc-950/85 text-rose-300',
};

const variantDot: Record<ToastVariant, string> = {
  info: 'bg-sky-400',
  success: 'bg-emerald-400',
  warning: 'bg-amber-400',
  error: 'bg-rose-400',
};

function ToastCard({
  toast,
  onDismiss,
}: {
  toast: ToastItem;
  onDismiss: (id: string) => void;
}) {
  const [paused, setPaused] = useState(false);
  const timerRef = useRef<number | undefined>(undefined);

  useEffect(() => {
    if (paused || toast.durationMs <= 0) {
      return;
    }

    timerRef.current = window.setTimeout(() => {
      onDismiss(toast.id);
    }, toast.durationMs);

    return () => {
      if (timerRef.current !== undefined) {
        window.clearTimeout(timerRef.current);
      }
    };
  }, [paused, toast.durationMs, toast.id, onDismiss]);

  return (
    <div
      className={`toast-enter pointer-events-auto flex w-80 items-start gap-3 rounded-xl border p-3 shadow-xl backdrop-blur-md ${variantStyles[toast.variant]}`}
      onMouseEnter={() => setPaused(true)}
      onMouseLeave={() => setPaused(false)}
      onFocus={() => setPaused(true)}
      onBlur={() => setPaused(false)}
    >
      <span className={`mt-1.5 size-2 shrink-0 rounded-full ${variantDot[toast.variant]}`} aria-hidden="true" />
      <div className="min-w-0 flex-1">
        <p className="text-sm font-semibold text-zinc-100">{toast.title}</p>
        <p className="mt-0.5 text-xs leading-relaxed text-zinc-300">{toast.message}</p>
      </div>
      <button
        type="button"
        onClick={() => onDismiss(toast.id)}
        aria-label={`Dismiss notification: ${toast.title}`}
        className="inline-flex size-6 shrink-0 items-center justify-center rounded-md text-zinc-400 transition-colors hover:bg-white/10 hover:text-zinc-100"
      >
        <svg aria-hidden="true" viewBox="0 0 20 20" fill="currentColor" className="size-4">
          <path d="M6.28 5.22a.75.75 0 0 0-1.06 1.06L8.94 10l-3.72 3.72a.75.75 0 1 0 1.06 1.06L10 11.06l3.72 3.72a.75.75 0 1 0 1.06-1.06L11.06 10l3.72-3.72a.75.75 0 0 0-1.06-1.06L10 8.94 6.28 5.22Z" />
        </svg>
      </button>
    </div>
  );
}

export function ToastStack({ toasts, onDismiss, suppressed }: ToastStackProps) {
  if (suppressed || toasts.length === 0) {
    return null;
  }

  return (
    <div
      role="region"
      aria-label="Notifications"
      aria-live="polite"
      className="pointer-events-none fixed top-6 right-6 z-40 flex flex-col gap-2.5"
    >
      {toasts.map((toast) => (
        <ToastCard key={toast.id} toast={toast} onDismiss={onDismiss} />
      ))}
    </div>
  );
}
