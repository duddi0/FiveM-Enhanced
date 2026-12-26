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
  voiceVisible?: boolean;
  range?: number;
  stamina?: number;
  stress?: number;
  oxygen?: number;
  underwater?: boolean;
  parachute?: string;
  radio?: number;
  transmitting?: boolean;
  cash?: number | null;
  bank?: number | null;
  walletVisible?: boolean;
  vehicle?: VehicleHudState | null;
}


export interface VehicleHudState {
  speed: number;
  altitude: number | null;
  nitro: boolean;
  harness: number | null;
  belt: 'On' | 'Off' | 'N/A';
  engine: number;
  fuel: number;
}
