import { useCallback, useEffect, useState } from 'react';
import { CorePanel } from './components/CorePanel';
import { Hud } from './components/Hud';
import { ToastStack } from './components/ToastStack';
import { fetchNui, isEnvBrowser, useNuiEvent } from './lib/nui';
import type { HudState, ToastItem, ToastVariant } from './types';

interface ToastPayload {
  title: string;
  message: string;
  variant?: ToastVariant;
  durationMs?: number;
}

const initialHud: HudState = {
  visible: true,
  playerName: isEnvBrowser() ? 'Browser Preview' : 'Player',
  serverId: isEnvBrowser() ? 1 : 0,
  health: isEnvBrowser() ? 88 : 100,
  armor: isEnvBrowser() ? 45 : 0,
};

export function App() {
  const [hud, setHud] = useState<HudState>(initialHud);
  const [panelOpen, setPanelOpen] = useState(false);
  const [toasts, setToasts] = useState<ToastItem[]>([]);

  useEffect(() => {
    if (isEnvBrowser()) {
      document.body.dataset.env = 'browser';
      return () => {
        delete document.body.dataset.env;
      };
    }
  }, []);

  const pushToast = useCallback((payload: ToastPayload) => {
    const id = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
    setToasts((prev) => [
      ...prev.slice(-3),
      {
        id,
        title: payload.title,
        message: payload.message,
        variant: payload.variant ?? 'info',
        durationMs: payload.durationMs ?? 4000,
      },
    ]);
  }, []);

  const dismissToast = useCallback((id: string) => {
    setToasts((prev) => prev.filter((item) => item.id !== id));
  }, []);

  useNuiEvent<Partial<HudState>>('hud:update', (payload) => {
    setHud((prev) => ({ ...prev, ...payload }));
  });

  useNuiEvent<{ open: boolean }>('panel:setOpen', (payload) => {
    setPanelOpen(Boolean(payload.open));
  });

  useNuiEvent<ToastPayload>('toast:show', (payload) => {
    pushToast(payload);
  });

  const handleClosePanel = useCallback(() => {
    setPanelOpen(false);
    void fetchNui('ui:close');
  }, []);

  const handlePingServer = useCallback(() => {
    void fetchNui('ui:pingServer', { message: 'Hello from Core NUI' });
    if (isEnvBrowser()) {
      pushToast({ title: 'Ping sent', message: 'Preview mode simulated server pong.', variant: 'success' });
    }
    handleClosePanel();
  }, [handleClosePanel, pushToast]);

  const handleRespawn = useCallback(() => {
    void fetchNui('ui:respawn');
    handleClosePanel();
  }, [handleClosePanel]);

  const handleTestToast = useCallback(() => {
    handleClosePanel();
    window.setTimeout(() => {
      pushToast({
        title: 'Core UI Ready',
        message: 'Toast notifications are working.',
        variant: 'info',
      });
    }, 80);
  }, [handleClosePanel, pushToast]);

  return (
    <main className="pointer-events-none relative h-full w-full">
      <Hud hud={hud} />

      {isEnvBrowser() && !panelOpen && (
        <div className="pointer-events-auto fixed top-6 left-6 flex gap-2">
          <button
            type="button"
            onClick={() => setPanelOpen(true)}
            className="rounded-lg border border-white/15 bg-zinc-900/90 px-3 py-1.5 text-xs font-medium text-zinc-100 hover:bg-zinc-800"
          >
            Open /ui Panel
          </button>
          <button
            type="button"
            onClick={() =>
              pushToast({
                title: 'Preview Toast',
                message: 'Browser preview notification.',
                variant: 'success',
              })
            }
            className="rounded-lg border border-emerald-400/25 bg-emerald-500/15 px-3 py-1.5 text-xs font-medium text-emerald-200 hover:bg-emerald-500/25"
          >
            Test Toast
          </button>
        </div>
      )}

      <ToastStack toasts={toasts} onDismiss={dismissToast} suppressed={panelOpen} />

      <CorePanel
        open={panelOpen}
        hud={hud}
        onClose={handleClosePanel}
        onPingServer={handlePingServer}
        onRespawn={handleRespawn}
        onTestToast={handleTestToast}
      />
    </main>
  );
}
