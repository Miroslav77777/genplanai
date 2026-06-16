import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import type {
  ChatMessage,
  ConnectionStatus,
  IncomingMessagePayload,
  OutgoingMessagePayload,
} from "./types";

const safeParseJson = (value: string) => {
  try {
    return JSON.parse(value) as unknown;
  } catch {
    return null;
  }
};

const isIncomingPayload = (value: unknown): value is IncomingMessagePayload =>
  typeof value === "object" && value !== null && !Array.isArray(value);

const buildAssistantMessage = (content: string, createdAt?: number, id?: string): ChatMessage => ({
  id: id ?? (crypto?.randomUUID ? crypto.randomUUID() : String(Date.now())),
  role: "assistant",
  content,
  createdAt: createdAt ?? Date.now(),
  status: "sent",
});

const formatStatusLabel = (status: string) => {
  const normalized = status.trim();
  if (!normalized) return "Статус обновлен";
  const labels: Record<string, string> = {
    connected: "Соединение установлено",
    thinking: "Думаю над запросом",
    exporting_scene: "Экспортирую сцену",
    sending_to_ai: "Отправляю в ИИ",
    error: "Ошибка",
  };
  return labels[normalized] ?? `Статус: ${normalized}`;
};

const decodeQuotedField = (raw: string, field: "content" | "text" | "message") => {
  const escapedField = field.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
  const match = raw.match(new RegExp(`"${escapedField}"\\s*:\\s*"((?:\\\\.|[^"\\\\])*)"`, "u"));
  if (!match) return "";

  try {
    return JSON.parse(`"${match[1]}"`) as string;
  } catch {
    return match[1];
  }
};

const extractTextFromMalformedPayload = (raw: string) => {
  for (const field of ["content", "text", "message"] as const) {
    const value = decodeQuotedField(raw, field);
    if (value.trim()) return value;
  }

  return "";
};

const extractTextFromUnknown = (value: unknown, depth = 0): string => {
  if (depth > 3) return "";

  if (typeof value === "string") {
    const trimmed = value.trim();
    if (!trimmed) return "";

    const parsed = safeParseJson(trimmed);
    if (parsed === null) return extractTextFromMalformedPayload(trimmed) || trimmed;

    if (typeof parsed === "string" && parsed !== value) {
      return extractTextFromUnknown(parsed, depth + 1);
    }

    if (isIncomingPayload(parsed)) {
      return extractTextFromPayload(parsed, depth + 1);
    }

    return trimmed;
  }

  if (isIncomingPayload(value)) {
    return extractTextFromPayload(value, depth + 1);
  }

  return "";
};

const extractTextFromPayload = (payload: IncomingMessagePayload, depth = 0): string => {
  for (const candidate of [payload.content, payload.text, payload.message]) {
    const text = extractTextFromUnknown(candidate, depth + 1);
    if (text) return text;
  }

  return payload.commands ? JSON.stringify(payload.commands, null, 2) : "";
};

const normalizeIncoming = (data: unknown): ChatMessage | null => {
  if (typeof data === "string") {
    const parsed = safeParseJson(data);

    if (isIncomingPayload(parsed)) {
      const text = extractTextFromPayload(parsed);
      if (!text) {
        if (!parsed.status) return null;
        return {
          id: parsed.id ?? (crypto?.randomUUID ? crypto.randomUUID() : String(Date.now())),
          role: "status",
          content: formatStatusLabel(parsed.status),
          createdAt: parsed.createdAt ?? Date.now(),
          statusCode: parsed.status,
        };
      }
      const role =
        parsed.role ?? (parsed.type?.includes("assistant") ? "assistant" : "system");
      return {
        id: parsed.id ?? (crypto?.randomUUID ? crypto.randomUUID() : String(Date.now())),
        role,
        content: text,
        createdAt: parsed.createdAt ?? Date.now(),
        status: "sent",
        statusCode: parsed.status,
      };
    }

    const text = extractTextFromUnknown(data);
    if (!text) return null;
    return buildAssistantMessage(text);
  }

  if (data instanceof ArrayBuffer) {
    const text = new TextDecoder().decode(data);
    if (!text.trim()) return null;
    return buildAssistantMessage(text);
  }

  return null;
};

export const useChatWebSocket = (url: string) => {
  const wsRef = useRef<WebSocket | null>(null);
  const [status, setStatus] = useState<ConnectionStatus>("connecting");
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [error, setError] = useState<string | null>(null);

  const connect = useCallback(
    (mode: "connect" | "reconnect" = "connect") => {
      if (wsRef.current) {
        wsRef.current.close();
      }

      setStatus(mode === "reconnect" ? "reconnecting" : "connecting");
      setError(null);

      const ws = new WebSocket(url);
      wsRef.current = ws;

      ws.onopen = () => {
        setStatus("open");
      };

      ws.onerror = () => {
        setStatus("error");
      };

      ws.onclose = () => {
        setStatus("closed");
      };

      ws.onmessage = (event) => {
        const normalized = normalizeIncoming(event.data);
        if (!normalized) return;

        setMessages((prev) => {
          const updated: ChatMessage[] = prev.map((message): ChatMessage =>
            message.role === "user" && message.status === "pending"
              ? { ...message, status: "sent" }
              : message
          );
          return [...updated, normalized];
        });
      };
    },
    [url]
  );

  useEffect(() => {
    connect("connect");
    return () => {
      wsRef.current?.close();
    };
  }, [connect]);

  const sendMessage = useCallback((text: string) => {
    const content = text.trim();
    if (!content) return false;

    const id = crypto?.randomUUID ? crypto.randomUUID() : String(Date.now());
    const message: ChatMessage = {
      id,
      role: "user",
      content,
      createdAt: Date.now(),
      status: "pending",
    };

    setMessages((prev) => [...prev, message]);

    const payload: OutgoingMessagePayload = {
      type: "user_message",
      id: message.id,
      message: message.content,
      createdAt: message.createdAt,
    };

    try {
      if (wsRef.current?.readyState === WebSocket.OPEN) {
        wsRef.current.send(JSON.stringify(payload));
        setMessages((prev) =>
          prev.map((item) => (item.id === id ? { ...item, status: "sent" } : item))
        );
        return true;
      }

      setMessages((prev) =>
        prev.map((item) => (item.id === id ? { ...item, status: "error" } : item))
      );
      setError("Соединение закрыто. Сообщение не отправлено.");
      return false;
    } catch {
      setMessages((prev) =>
        prev.map((item) => (item.id === id ? { ...item, status: "error" } : item))
      );
      setError("Ошибка отправки сообщения.");
      return false;
    }
  }, []);

  const isWaiting = useMemo(() => {
    for (let index = messages.length - 1; index >= 0; index -= 1) {
      const candidate = messages[index];
      if (candidate.role === "status") continue;
      return candidate.role === "user" && candidate.status !== "error";
    }
    return false;
  }, [messages]);

  return {
    status,
    messages,
    error,
    sendMessage,
    reconnect: () => connect("reconnect"),
    isWaiting,
  } as const;
};
