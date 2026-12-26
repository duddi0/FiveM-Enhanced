import { useCallback, useEffect, useRef, useState } from 'react';
import { fetchNui, isEnvBrowser, useNuiEvent } from '../lib/nui';
import { ChatInput } from './ChatInput';
import { renderFormattedText } from './formatChat';
import type { ChatMessage, ChatSuggestion, ChatVisibilityMode } from './types';

interface IncomingMessagePayload {
  author?: string;
  text?: string;
  color?: [number, number, number];
  mode?: string;
}

interface SuggestionsPayload {
  suggestions?: ChatSuggestion[];
}

const MAX_MESSAGES = 50;
const AUTO_HIDE_MS = 6000;

export function ChatBox() {
  const [messages, setMessages] = useState<ChatMessage[]>(() =>
    isEnvBrowser()
      ? [
          {
            id: 'preview-1',
            author: '',
            text: '^2* Connected to FiveM Enhanced dev server.',
            timestamp: '23:55',
          },
          {
            id: 'preview-2',
            author: 'duddi1',
            text: 'Welcome! Press T to chat or type /ui.',
            color: [96, 165, 250],
            timestamp: '23:55',
          },
        ]
      : [],
  );
  const [suggestions, setSuggestions] = useState<ChatSuggestion[]>(() =>
    isEnvBrowser()
      ? [
          { name: '/ui', help: 'Toggle Core control panel' },
          { name: '/respawn', help: 'Respawn player at Legion Square' },
          {
            name: '/toggleChat',
            help: 'Cycle chat visibility mode',
            params: [{ name: 'mode', help: 'whenactive | visible | hidden' }],
          },
          { name: '/clearchat', help: 'Clear chat messages' },
        ]
      : [],
  );
  const [history, setHistory] = useState<string[]>([]);
  const [inputOpen, setInputOpen] = useState(false);
  const [visibility, setVisibility] = useState<ChatVisibilityMode>('whenactive');
  const [recentlyActive, setRecentlyActive] = useState(isEnvBrowser());

  const feedRef = useRef<HTMLDivElement | null>(null);
  const hideTimerRef = useRef<number | undefined>(undefined);

  const bumpActivity = useCallback(() => {
    setRecentlyActive(true);
    if (hideTimerRef.current !== undefined) {
      window.clearTimeout(hideTimerRef.current);
    }
    hideTimerRef.current = window.setTimeout(() => {
      setRecentlyActive(false);
    }, AUTO_HIDE_MS);
  }, []);

  useEffect(() => {
    void fetchNui('chat:loaded').catch(() => {});
    return () => {
      if (hideTimerRef.current !== undefined) {
        window.clearTimeout(hideTimerRef.current);
      }
    };
  }, []);

  useEffect(() => {
    if (feedRef.current) {
      feedRef.current.scrollTop = feedRef.current.scrollHeight;
    }
  }, [messages, inputOpen]);

  useNuiEvent<{ open?: boolean }>('chat:open', (payload) => {
    const next = Boolean(payload?.open);
    setInputOpen(next);
    if (next) {
      bumpActivity();
    }
  });

  useNuiEvent<IncomingMessagePayload>('chat:message', (payload) => {
    if (!payload?.text && !payload?.author) {
      return;
    }
    const now = new Date();
    const timestamp = now.toTimeString().slice(0, 5);
    setMessages((prev) => [
      ...prev.slice(-(MAX_MESSAGES - 1)),
      {
        id: `${now.getTime()}-${Math.random().toString(36).slice(2, 7)}`,
        author: payload.author ?? '',
        text: payload.text ?? '',
        color: payload.color,
        mode: payload.mode,
        timestamp,
      },
    ]);
    bumpActivity();
  });

  useNuiEvent<SuggestionsPayload>('chat:suggestions', (payload) => {
    const incoming = payload?.suggestions;
    if (!Array.isArray(incoming) || incoming.length === 0) {
      return;
    }
    setSuggestions((prev) => {
      const map = new Map<string, ChatSuggestion>();
      for (const s of prev) {
        map.set(s.name.toLowerCase(), s);
      }
      for (const s of incoming) {
        if (s?.name) {
          map.set(s.name.toLowerCase(), s);
        }
      }
      return Array.from(map.values());
    });
  });

  useNuiEvent<{ name?: string }>('chat:removeSuggestion', (payload) => {
    if (!payload?.name) {
      return;
    }
    const target = payload.name.toLowerCase();
    setSuggestions((prev) => prev.filter((s) => s.name.toLowerCase() !== target));
  });

  useNuiEvent('chat:clear', () => {
    setMessages([]);
  });

  useNuiEvent<{ mode?: ChatVisibilityMode }>('chat:setVisibility', (payload) => {
    if (payload?.mode) {
      setVisibility(payload.mode);
    }
  });

  const handleSubmit = (message: string) => {
    setInputOpen(false);
    if (message) {
      setHistory((prev) => [message, ...prev.filter((item) => item !== message)].slice(0, 30));
    }
    void fetchNui('chat:submit', { message }).catch(() => {});
    bumpActivity();
  };

  const handleCancel = () => {
    setInputOpen(false);
    void fetchNui('chat:close').catch(() => {});
    bumpActivity();
  };

  const showMessages =
    inputOpen ||
    (visibility === 'visible' && messages.length > 0) ||
    (visibility === 'whenactive' && recentlyActive && messages.length > 0);

  if (!showMessages && !inputOpen) {
    return null;
  }

  return (
    <section
      aria-label="Game Chat"
      className="pointer-events-none fixed top-6 left-6 z-30 flex w-[28rem] max-w-[calc(100vw-3rem)] flex-col"
    >
      {showMessages && messages.length > 0 && (
        <div
          ref={feedRef}
          role="log"
          aria-live="polite"
          className="flex max-h-64 flex-col gap-1 overflow-y-auto rounded-xl border border-white/12 bg-zinc-950/82 p-3 text-sm"
        >
          {messages.map((msg) => {
            const authorColor = msg.color
              ? `rgb(${msg.color[0]}, ${msg.color[1]}, ${msg.color[2]})`
              : '#7dd3fc';

            return (
              <div key={msg.id} className="leading-snug break-words text-zinc-100">
                <span className="mr-1.5 font-mono text-[10px] text-zinc-500">{msg.timestamp}</span>
                {msg.author && (
                  <span className="mr-1.5 font-semibold" style={{ color: authorColor }}>
                    {msg.author}:
                  </span>
                )}
                <span>{renderFormattedText(msg.text)}</span>
              </div>
            );
          })}
        </div>
      )}

      <ChatInput
        open={inputOpen}
        suggestions={suggestions}
        history={history}
        onSubmit={handleSubmit}
        onCancel={handleCancel}
      />
    </section>
  );
}
