export type ChatVisibilityMode = 'whenactive' | 'visible' | 'hidden';

export interface ChatMessage {
  id: string;
  author: string;
  text: string;
  color?: [number, number, number];
  mode?: string;
  timestamp: string;
}

export interface ChatParam {
  name: string;
  help: string;
}

export interface ChatSuggestion {
  name: string;
  help: string;
  params?: ChatParam[];
}
