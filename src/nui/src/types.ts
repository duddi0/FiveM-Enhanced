export type ToastVariant = 'info' | 'success' | 'warning' | 'error';

export interface ToastItem {
  id: string;
  title: string;
  message: string;
  variant: ToastVariant;
  durationMs: number;
}

export interface HudState {
  visible: boolean;
  playerName: string;
  serverId: number;
  health: number;
  armor: number;
  hunger?: number;
  thirst?: number;
  talking?: boolean;
  range?: number;
}

