import { useCallback, useEffect, useRef, useState } from 'react';
import { ChatDebugControls } from '../chat/ChatDebugControls';
import {
  dispatchNuiEvent,
  subscribeNuiDebugLog,
  type NuiDebugLogEntry,
} from '../lib/nui';
import type { HudState, ToastVariant } from '../types';

interface DebugToolbarProps {
  hud: HudState;
  panelOpen: boolean;
}

interface Position {
  left: number;
  top: number;
}

const TOAST_VARIANTS: ToastVariant[] = ['info', 'success', 'warning', 'error'];
const MARGIN = 16;

export function DebugToolbar({ hud, panelOpen }: DebugToolbarProps) {
  const [open, setOpen] = useState(false);
  const [position, setPosition] = useState<Position | null>(null);
  const [dragging, setDragging] = useState(false);
  const [announcement, setAnnouncement] = useState('');
  const [customType, setCustomType] = useState('toast:show');
  const [customPayload, setCustomPayload] = useState(
    '{\n  "title": "Custom Event",\n  "message": "Sent from UI debugger",\n  "variant": "info"\n}',
  );
  const [customError, setCustomError] = useState<string | null>(null);
  const [logs, setLogs] = useState<NuiDebugLogEntry[]>([]);

  const panelRef = useRef<HTMLDivElement | null>(null);
  const handleRef = useRef<HTMLButtonElement | null>(null);
  const dragOffsetRef = useRef<{ x: number; y: number }>({ x: 0, y: 0 });
  const announceTimerRef = useRef<number | undefined>(undefined);

  const clampPosition = useCallback((left: number, top: number): Position => {
    const el = panelRef.current;
    const width = el?.offsetWidth ?? 320;
    const height = el?.offsetHeight ?? 480;
    const maxLeft = Math.max(0, window.innerWidth - width);
    const maxTop = Math.max(0, window.innerHeight - height);
    return {
      left: Math.max(0, Math.min(left, maxLeft)),
      top: Math.max(0, Math.min(top, maxTop)),
    };
  }, []);

  const announce = useCallback((msg: string) => {
    setAnnouncement(msg);
    if (announceTimerRef.current !== undefined) {
      window.clearTimeout(announceTimerRef.current);
    }
    announceTimerRef.current = window.setTimeout(() => setAnnouncement(''), 1000);
  }, []);

  useEffect(() => {
    return subscribeNuiDebugLog((entry) => {
      const now = new Date();
      const timestamp = now.toTimeString().slice(0, 8);
      setLogs((prev) => [
        {
          ...entry,
          id: `${now.getTime()}-${Math.random().toString(36).slice(2, 7)}`,
          timestamp,
        },
        ...prev.slice(0, 29),
      ]);
    });
  }, []);

  useEffect(() => {
    const handleResize = () => {
      setPosition((prev) => (prev ? clampPosition(prev.left, prev.top) : prev));
    };
    window.addEventListener('resize', handleResize);
    return () => {
      window.removeEventListener('resize', handleResize);
      if (announceTimerRef.current !== undefined) {
        window.clearTimeout(announceTimerRef.current);
      }
    };
  }, [clampPosition]);

  const startDrag = (event: React.PointerEvent<HTMLElement>) => {
    const target = event.target as HTMLElement;
    const interactive = target.closest('button, input, select, textarea, a');
    if (event.button !== 0 || (interactive && interactive !== handleRef.current)) {
      return;
    }

    const panel = panelRef.current;
    const captureTarget = handleRef.current ?? event.currentTarget;
    if (!panel) {
      return;
    }

    const rect = panel.getBoundingClientRect();
    dragOffsetRef.current = {
      x: event.clientX - rect.left,
      y: event.clientY - rect.top,
    };
    setPosition({ left: rect.left, top: rect.top });
    setDragging(true);
    captureTarget.setPointerCapture(event.pointerId);
  };

  const moveDrag = (event: React.PointerEvent<HTMLElement>) => {
    if (!dragging) {
      return;
    }
    const next = clampPosition(
      event.clientX - dragOffsetRef.current.x,
      event.clientY - dragOffsetRef.current.y,
    );
    setPosition(next);
  };

  const stopDrag = () => {
    setDragging(false);
  };

  const handleDragKeyDown = (event: React.KeyboardEvent<HTMLButtonElement>) => {
    const step = event.shiftKey ? 48 : 16;
    let dx = 0;
    let dy = 0;
    let label = '';

    if (event.key === 'ArrowLeft') {
      dx = -step;
      label = 'moved left';
    } else if (event.key === 'ArrowRight') {
      dx = step;
      label = 'moved right';
    } else if (event.key === 'ArrowUp') {
      dy = -step;
      label = 'moved up';
    } else if (event.key === 'ArrowDown') {
      dy = step;
      label = 'moved down';
    } else {
      return;
    }

    event.preventDefault();
    const rect = panelRef.current?.getBoundingClientRect();
    const baseLeft = position?.left ?? rect?.left ?? MARGIN;
    const baseTop = position?.top ?? rect?.top ?? MARGIN;
    setPosition(clampPosition(baseLeft + dx, baseTop + dy));
    announce(`UI Debugger ${label}`);
  };

  const dockSide = (side: 'left' | 'right') => {
    const panel = panelRef.current;
    const width = panel?.offsetWidth ?? 320;
    const rect = panel?.getBoundingClientRect();
    const top = position?.top ?? rect?.top ?? MARGIN;
    const targetLeft = side === 'left' ? MARGIN : window.innerWidth - width - MARGIN;
    setPosition(clampPosition(targetLeft, top));
    announce(`UI Debugger docked ${side}`);
  };

  const updateHud = (patch: Partial<HudState>) => {
    dispatchNuiEvent('hud:update', patch);
  };

  const handleSendCustom = () => {
    setCustomError(null);
    const trimmedType = customType.trim();
    if (!trimmedType) {
      setCustomError('Event type is required.');
      return;
    }

    try {
      const parsed: unknown = customPayload.trim() ? JSON.parse(customPayload) : {};
      dispatchNuiEvent(trimmedType, parsed);
    } catch {
      setCustomError('Invalid JSON payload.');
    }
  };

  const triggerToast = (variant: ToastVariant) => {
    dispatchNuiEvent('toast:show', {
      title: `${variant[0].toUpperCase()}${variant.slice(1)} Toast`,
      message: `Sample ${variant} notification from debugger.`,
      variant,
    });
  };

  return (
    <aside aria-label="NUI Browser Debugger" className="pointer-events-none fixed inset-0 z-50">
      <div className="visually-hidden" aria-live="polite">
        {announcement}
      </div>

      {open && (
        <div
          ref={panelRef}
          style={
            position
              ? { left: `${position.left}px`, top: `${position.top}px` }
              : { right: `${MARGIN}px`, bottom: '3.5rem' }
          }
          className="pointer-events-auto fixed flex max-h-[calc(100vh-4.5rem)] w-80 flex-col gap-3 overflow-y-auto rounded-2xl border border-white/12 bg-zinc-950/92 p-4 text-xs text-zinc-200"
        >
          <div
            onPointerDown={startDrag}
            onPointerMove={moveDrag}
            onPointerUp={stopDrag}
            onPointerCancel={stopDrag}
            className="flex items-center justify-between gap-2 border-b border-white/10 pb-2"
          >
            <div className="flex min-w-0 items-center gap-2">
              <button
                ref={handleRef}
                type="button"
                onLostPointerCapture={stopDrag}
                onKeyDown={handleDragKeyDown}
                aria-label="Move UI Debugger panel. Drag or use arrow keys."
                className={`drag-handle inline-flex size-6 shrink-0 items-center justify-center rounded-md border border-white/10 bg-zinc-900 text-zinc-300 hover:bg-zinc-800 ${dragging ? 'dragging' : ''}`}
              >
                <svg aria-hidden="true" viewBox="0 0 16 16" fill="currentColor" className="size-3.5">
                  <path d="M5 3.5a1 1 0 1 1-2 0 1 1 0 0 1 2 0Zm0 4.5a1 1 0 1 1-2 0 1 1 0 0 1 2 0Zm0 4.5a1 1 0 1 1-2 0 1 1 0 0 1 2 0Zm6-9a1 1 0 1 1-2 0 1 1 0 0 1 2 0Zm0 4.5a1 1 0 1 1-2 0 1 1 0 0 1 2 0Zm0 4.5a1 1 0 1 1-2 0 1 1 0 0 1 2 0Z" />
                </svg>
              </button>
              <div className="min-w-0 select-none">
                <p className="truncate text-sm font-semibold text-zinc-100">UI Debugger</p>
                <p className="truncate text-[10px] text-zinc-400">Drag bar or use arrows</p>
              </div>
            </div>

            <div className="flex shrink-0 items-center gap-1">
              <button
                type="button"
                onClick={() => dockSide('left')}
                aria-label="Move debugger left"
                title="Dock left"
                className="inline-flex h-6 items-center rounded border border-white/10 bg-zinc-900 px-1.5 text-[10px] text-zinc-300 hover:bg-zinc-800"
              >
                L
              </button>
              <button
                type="button"
                onClick={() => dockSide('right')}
                aria-label="Move debugger right"
                title="Dock right"
                className="inline-flex h-6 items-center rounded border border-white/10 bg-zinc-900 px-1.5 text-[10px] text-zinc-300 hover:bg-zinc-800"
              >
                R
              </button>
              <button
                type="button"
                onClick={() => setOpen(false)}
                aria-label="Close debugger"
                className="inline-flex size-6 items-center justify-center rounded-md text-zinc-400 hover:bg-white/10 hover:text-zinc-100"
              >
                <svg aria-hidden="true" viewBox="0 0 20 20" fill="currentColor" className="size-4">
                  <path d="M6.28 5.22a.75.75 0 0 0-1.06 1.06L8.94 10l-3.72 3.72a.75.75 0 1 0 1.06 1.06L10 11.06l3.72 3.72a.75.75 0 1 0 1.06-1.06L11.06 10l3.72-3.72a.75.75 0 0 0-1.06-1.06L10 8.94 6.28 5.22Z" />
                </svg>
              </button>
            </div>
          </div>

          {/* Views */}
          <div className="flex flex-col gap-1.5">
            <p className="text-[10px] font-semibold tracking-wider text-zinc-400 uppercase">Views</p>
            <div className="grid grid-cols-2 gap-2">
              <button
                type="button"
                onClick={() => updateHud({ visible: !hud.visible })}
                className="rounded-lg border border-white/10 bg-zinc-900 px-2.5 py-1.5 font-medium text-zinc-100 hover:bg-zinc-800"
              >
                {hud.visible ? 'Hide HUD' : 'Show HUD'}
              </button>
              <button
                type="button"
                onClick={() => dispatchNuiEvent('panel:setOpen', { open: !panelOpen })}
                className="rounded-lg border border-sky-400/25 bg-sky-500/15 px-2.5 py-1.5 font-medium text-sky-100 hover:bg-sky-500/25"
              >
                {panelOpen ? 'Close /ui' : 'Open /ui'}
              </button>
            </div>
            <button
              type="button"
              onClick={() =>
                updateHud({
                  vehicle: hud.vehicle
                    ? null
                    : { speed: 128, altitude: 14, nitro: true, harness: 85, belt: 'On', engine: 92, fuel: 64 },
                })
              }
              className="rounded-lg border border-white/10 bg-zinc-900 px-2.5 py-1.5 font-medium text-zinc-100 hover:bg-zinc-800"
            >
              {hud.vehicle ? 'Hide Vehicle HUD' : 'Preview Vehicle HUD'}
            </button>
          </div>

          {/* Mock HUD state */}
          <div className="flex flex-col gap-2 border-t border-white/10 pt-2.5">
            <p className="text-[10px] font-semibold tracking-wider text-zinc-400 uppercase">HUD State</p>
            <div className="grid grid-cols-3 gap-2">
              <label className="col-span-2 flex flex-col gap-1">
                <span className="text-[10px] text-zinc-400">Player Name</span>
                <input
                  type="text"
                  value={hud.playerName}
                  onChange={(e) => updateHud({ playerName: e.target.value })}
                  className="rounded-md border border-white/10 bg-zinc-900 px-2 py-1 text-xs text-zinc-100"
                />
              </label>
              <label className="flex flex-col gap-1">
                <span className="text-[10px] text-zinc-400">ID</span>
                <input
                  type="number"
                  min={0}
                  value={hud.serverId}
                  onChange={(e) => updateHud({ serverId: Number(e.target.value) || 0 })}
                  className="rounded-md border border-white/10 bg-zinc-900 px-2 py-1 text-xs text-zinc-100 tabular-nums"
                />
              </label>
            </div>

            <label className="flex flex-col gap-1">
              <div className="flex justify-between text-[11px]">
                <span className="text-zinc-400">Health</span>
                <span className="tabular-nums text-emerald-300">{Math.round(hud.health)}%</span>
              </div>
              <input
                type="range"
                min={0}
                max={100}
                value={hud.health}
                onChange={(e) => updateHud({ health: Number(e.target.value) })}
                className="accent-emerald-400"
              />
            </label>

            <label className="flex flex-col gap-1">
              <div className="flex justify-between text-[11px]">
                <span className="text-zinc-400">Armor</span>
                <span className="tabular-nums text-sky-300">{Math.round(hud.armor)}%</span>
              </div>
              <input
                type="range"
                min={0}
                max={100}
                value={hud.armor}
                onChange={(e) => updateHud({ armor: Number(e.target.value) })}
                className="accent-sky-400"
              />
            </label>

            <div className="grid grid-cols-3 gap-1.5">
              <button
                type="button"
                onClick={() => updateHud({ health: 100, armor: 100 })}
                className="rounded-md border border-emerald-400/25 bg-emerald-500/10 py-1 text-[11px] text-emerald-200 hover:bg-emerald-500/20"
              >
                Full
              </button>
              <button
                type="button"
                onClick={() => updateHud({ health: 22, armor: 10 })}
                className="rounded-md border border-amber-400/25 bg-amber-500/10 py-1 text-[11px] text-amber-200 hover:bg-amber-500/20"
              >
                Low HP
              </button>
              <button
                type="button"
                onClick={() => updateHud({ health: 0, armor: 0 })}
                className="rounded-md border border-rose-400/25 bg-rose-500/10 py-1 text-[11px] text-rose-200 hover:bg-rose-500/20"
              >
                Dead
              </button>
            </div>
          </div>

          {/* Toasts */}
          <div className="flex flex-col gap-1.5 border-t border-white/10 pt-2.5">
            <p className="text-[10px] font-semibold tracking-wider text-zinc-400 uppercase">Toasts</p>
            <div className="grid grid-cols-4 gap-1.5">
              {TOAST_VARIANTS.map((variant) => (
                <button
                  key={variant}
                  type="button"
                  onClick={() => triggerToast(variant)}
                  className="rounded-md border border-white/10 bg-zinc-900 py-1 text-[11px] capitalize text-zinc-100 hover:bg-zinc-800"
                >
                  {variant}
                </button>
              ))}
            </div>
          </div>

          <ChatDebugControls />

          {/* Custom event sender */}
          <div className="flex flex-col gap-1.5 border-t border-white/10 pt-2.5">
            <p className="text-[10px] font-semibold tracking-wider text-zinc-400 uppercase">Send NUI Event</p>
            <input
              type="text"
              value={customType}
              onChange={(e) => setCustomType(e.target.value)}
              aria-label="Event type"
              placeholder="event:name"
              className="rounded-md border border-white/10 bg-zinc-900 px-2 py-1 font-mono text-[11px] text-zinc-100"
            />
            <textarea
              rows={3}
              value={customPayload}
              onChange={(e) => setCustomPayload(e.target.value)}
              aria-label="JSON payload"
              className="rounded-md border border-white/10 bg-zinc-900 px-2 py-1 font-mono text-[11px] text-zinc-100"
            />
            {customError && <p className="text-[11px] text-rose-400">{customError}</p>}
            <button
              type="button"
              onClick={handleSendCustom}
              className="rounded-lg border border-sky-400/25 bg-sky-500/15 py-1.5 font-medium text-sky-100 hover:bg-sky-500/25"
            >
              Dispatch Event
            </button>
          </div>

          {/* Event log */}
          <div className="flex flex-col gap-1.5 border-t border-white/10 pt-2.5">
            <div className="flex items-center justify-between">
              <p className="text-[10px] font-semibold tracking-wider text-zinc-400 uppercase">
                Event Log ({logs.length})
              </p>
              {logs.length > 0 && (
                <button
                  type="button"
                  onClick={() => setLogs([])}
                  className="text-[10px] text-zinc-400 hover:text-zinc-100"
                >
                  Clear
                </button>
              )}
            </div>
            <div className="flex max-h-32 flex-col gap-1 overflow-y-auto rounded-lg border border-white/10 bg-zinc-900/80 p-2 font-mono text-[10px]">
              {logs.length === 0 ? (
                <p className="text-zinc-500">No events yet.</p>
              ) : (
                logs.map((entry) => (
                  <div key={entry.id} className="truncate text-zinc-300">
                    <span className="text-zinc-500">{entry.timestamp}</span>{' '}
                    <span className={entry.direction === 'in' ? 'text-emerald-400' : 'text-sky-400'}>
                      {entry.direction === 'in' ? 'IN' : 'OUT'}
                    </span>{' '}
                    <span className="text-zinc-100">{entry.type}</span>
                  </div>
                ))
              )}
            </div>
          </div>
        </div>
      )}

      <button
        type="button"
        onClick={() => setOpen((prev) => !prev)}
        aria-expanded={open}
        className="pointer-events-auto fixed left-4 bottom-4 inline-flex min-h-8 items-center gap-2 rounded-lg border border-sky-400/35 bg-zinc-950/90 px-3 py-1.5 text-xs font-semibold text-sky-200 transition-colors hover:bg-zinc-900"
      >
        <span className={`size-2 rounded-full ${open ? 'bg-emerald-400' : 'bg-sky-400'}`} aria-hidden="true" />
        <span>{open ? 'Hide UI Debugger' : 'Debug UI'}</span>
      </button>
    </aside>
  );
}

