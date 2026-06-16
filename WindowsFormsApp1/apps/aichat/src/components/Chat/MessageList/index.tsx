import { useEffect, useRef } from "react";
import { Box, Typography } from "@mui/material";
import type { ChatMessage } from "../types";
import { MessageItem } from "../MessageItem";
import { StatusItem } from "../StatusItem";
import styles from "./index.module.css";

interface MessageListProps {
  messages: ChatMessage[];
  isWaiting: boolean;
}

export const MessageList = ({ messages, isWaiting }: MessageListProps) => {
  const endRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    endRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [messages, isWaiting]);

  if (messages.length === 0) {
    return (
      <Box className={styles.empty}>
        <Typography variant="h6">Добро пожаловать в CAD AI</Typography>
        <Typography variant="body2" color="text.secondary">
          Напишите команду, например: "перемести объект 4 на 15 метров вправо".
        </Typography>
      </Box>
    );
  }

  return (
    <div className={styles.list}>
      {messages.map((message) =>
        message.role === "status" ? (
          <StatusItem key={message.id} message={message} />
        ) : (
          <MessageItem key={message.id} message={message} />
        )
      )}
      {isWaiting && (
        <div className={styles.typing}>
          <span />
          <span />
          <span />
        </div>
      )}
      <div ref={endRef} />
    </div>
  );
};
