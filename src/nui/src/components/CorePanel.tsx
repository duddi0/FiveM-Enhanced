import { useEffect, useRef } from 'react';
import type { HudState } from '../types';

interface CorePanelProps {
  open: boolean;
  hud: HudState;
  onClose: () => void;
  onPingServer: () => void;
  onRespawn: () => void;
  onTestToast: () => void;
}

export function CorePanel({
  open,
  hud,
  onClose,
  onPingServer,
  onRespawn,
  onTestToast,
}: CorePanelProps) {
  const dialogRef = useRef<HTMLDialogElement | null>(null);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) {
      return;
    }

    if (open && !dialog.open) {
      dialog.showModal();
    } else if (!open && dialog.open) {
      dialog.close();
    }
  }, [open]);

  const handleDismiss = () => {
    const dialog = dialogRef.current;
    if (dialog?.open) {
      dialog.close();
    }
    if (open) {
      onClose();
    }
  };

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby="core-panel-title"
      onCancel={(e) => {
        e.preventDefault();
        handleDismiss();
      }}
      onClose={() => {
        if (open) {
          onClose();
        }
      }}
      className="pointer-events-auto m-auto w-full max-w-md rounded-2xl border border-white/15 bg-zinc-950/95 p-0 text-zinc-100"
    >
      <div className="flex items-center justify-between border-b border-white/10 px-5 py-4">
        <div>
          <h1 id="core-panel-title" className="text-base font-semibold tracking-tight text-zinc-100">
            FiveM Enhanced Core
          </h1>
          <p className="mt-0.5 text-xs text-zinc-400">
            Connected as {hud.playerName} (ID #{hud.serverId})
          </p>
        </div>
        <button
          type="button"
          onClick={handleDismiss}
          aria-label="Close panel"
          className="inline-flex size-8 items-center justify-center rounded-lg border border-white/10 bg-zinc-900 text-zinc-300 transition-colors hover:bg-zinc-800 hover:text-white"
        >
          <svg aria-hidden="true" viewBox="0 0 20 20" fill="currentColor" className="size-4">
            <path d="M6.28 5.22a.75.75 0 0 0-1.06 1.06L8.94 10l-3.72 3.72a.75.75 0 1 0 1.06 1.06L10 11.06l3.72 3.72a.75.75 0 1 0 1.06-1.06L11.06 10l3.72-3.72a.75.75 0 0 0-1.06-1.06L10 8.94 6.28 5.22Z" />
          </svg>
        </button>
      </div>

      <div className="flex flex-col gap-3 p-5">
        <div className="grid grid-cols-2 gap-3 rounded-xl border border-white/10 bg-zinc-900/70 p-3 text-xs">
          <div>
            <p className="text-zinc-400">Health</p>
            <p className="mt-0.5 text-lg font-semibold text-emerald-400 tabular-nums">{Math.round(hud.health)}%</p>
          </div>
          <div>
            <p className="text-zinc-400">Armor</p>
            <p className="mt-0.5 text-lg font-semibold text-sky-400 tabular-nums">{Math.round(hud.armor)}%</p>
          </div>
        </div>

        <button
          type="button"
          autoFocus
          onClick={onPingServer}
          className="flex min-h-10 items-center justify-between rounded-xl border border-sky-400/25 bg-sky-500/15 px-4 py-2.5 text-left text-sm font-medium text-sky-100 transition-colors hover:bg-sky-500/25"
        >
          <span>Ping Server</span>
          <span className="text-xs text-sky-300">core:server:ping</span>
        </button>

        <button
          type="button"
          onClick={onRespawn}
          className="flex min-h-10 items-center justify-between rounded-xl border border-emerald-400/25 bg-emerald-500/15 px-4 py-2.5 text-left text-sm font-medium text-emerald-100 transition-colors hover:bg-emerald-500/25"
        >
          <span>Respawn Player</span>
          <span className="text-xs text-emerald-300">Legion Square</span>
        </button>

        <button
          type="button"
          onClick={onTestToast}
          className="flex min-h-10 items-center justify-between rounded-xl border border-white/10 bg-zinc-900 px-4 py-2.5 text-left text-sm font-medium text-zinc-100 transition-colors hover:bg-zinc-800"
        >
          <span>Test Notification</span>
          <span className="text-xs text-zinc-400">Toast</span>
        </button>
      </div>

      <div className="flex items-center justify-between border-t border-white/10 px-5 py-3 text-[11px] text-zinc-400">
        <span>Press Esc to close and return to game</span>
        <button
          type="button"
          onClick={handleDismiss}
          className="rounded-md px-2 py-1 font-medium text-zinc-200 hover:bg-white/10"
        >
          Close
        </button>
      </div>
    </dialog>
  );
}
