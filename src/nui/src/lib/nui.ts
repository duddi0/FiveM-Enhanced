import { useEffect, useRef } from 'react';

declare global {
  interface Window {
    GetParentResourceName?: () => string;
  }
}

export interface NuiMessage<T = unknown> {
  type: string;
  payload: T;
}

export const isEnvBrowser = (): boolean => !window.GetParentResourceName;

export function getResourceName(): string {
  return window.GetParentResourceName ? window.GetParentResourceName() : 'core';
}

export async function fetchNui<TResponse = { ok: boolean }>(
  eventName: string,
  data: Record<string, unknown> = {},
  mockData?: TResponse,
): Promise<TResponse> {
  if (isEnvBrowser()) {
    return (mockData ?? ({ ok: true } as TResponse));
  }

  const response = await fetch(`https://${getResourceName()}/${eventName}`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json; charset=UTF-8',
    },
    body: JSON.stringify(data),
  });

  if (!response.ok) {
    throw new Error(`NUI callback '${eventName}' failed with HTTP ${response.status}`);
  }

  return (await response.json()) as TResponse;
}

export function useNuiEvent<T = unknown>(
  type: string,
  handler: (payload: T) => void,
): void {
  const savedHandler = useRef(handler);

  useEffect(() => {
    savedHandler.current = handler;
  }, [handler]);

  useEffect(() => {
    const listener = (event: MessageEvent<NuiMessage<T>>) => {
      if (event.data && event.data.type === type) {
        savedHandler.current(event.data.payload);
      }
    };

    window.addEventListener('message', listener);
    return () => window.removeEventListener('message', listener);
  }, [type]);
}
