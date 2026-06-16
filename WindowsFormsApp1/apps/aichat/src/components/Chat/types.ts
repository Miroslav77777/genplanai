export type MessageRole = "user" | "assistant" | "system" | "status";
export type MessageStatus = "pending" | "sent" | "error";

export interface ChatMessage {
  id: string;
  role: MessageRole;
  content: string;
  createdAt: number;
  status?: MessageStatus;
  statusCode?: string;
}

export type ConnectionStatus =
  | "connecting"
  | "reconnecting"
  | "open"
  | "closed"
  | "error";

export interface OutgoingMessagePayload {
  type: "user_message";
  id: string;
  message: string;
  createdAt: number;
}

export interface IncomingMessagePayload {
  type?: string;
  role?: MessageRole;
  content?: string;
  text?: string;
  message?: string;
  status?: string;
  commands?: unknown;
  createdAt?: number;
  id?: string;
}
