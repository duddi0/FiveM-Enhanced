import { Services } from './gameplay/Services';
import { Prompt } from './gameplay/Prompt';
import { useCallback, useEffect, useState } from 'react';
import { AuthScreen } from './auth/AuthScreen';
import { ChatBox } from './chat/ChatBox';
import { CorePanel } from './components/CorePanel';
import { DebugToolbar } from './components/DebugToolbar';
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
  ...(isEnvBrowser() ? { hunger: 74, thirst: 61, stamina: 92, stress: 32, oxygen: 100,
    radio: 12, cash: 125050, bank: 2499910, walletVisible: true, range: 8, talking: true, voiceVisible: true, parachute: "Ready" } : {}),
};

export function App() {
  const [auth, setAuth] = useState(!isEnvBrowser() || window.location.hash === "#auth");
  useNuiEvent("auth:complete", () => setAuth(false));
  return auth ? <AuthScreen finish={() => setAuth(false)} /> : <Game />;
}

function Game() {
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
      <ChatBox />
      <Hud hud={hud} />
      <Prompt />
      <Services />

      {isEnvBrowser() && <DebugToolbar hud={hud} panelOpen={panelOpen} />}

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




