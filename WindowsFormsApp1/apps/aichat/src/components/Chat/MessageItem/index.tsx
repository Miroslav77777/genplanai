import { Avatar, Box, Chip, Paper, Typography } from "@mui/material";
import SmartToyRoundedIcon from "@mui/icons-material/SmartToyRounded";
import PersonRoundedIcon from "@mui/icons-material/PersonRounded";
import ErrorOutlineRoundedIcon from "@mui/icons-material/ErrorOutlineRounded";
import type { ChatMessage } from "../types";
import styles from "./index.module.css";

interface MessageItemProps {
  message: ChatMessage;
}

const formatTime = (timestamp: number) =>
  new Intl.DateTimeFormat("ru-RU", {
    hour: "2-digit",
    minute: "2-digit",
  }).format(new Date(timestamp));

export const MessageItem = ({ message }: MessageItemProps) => {
  const isUser = message.role === "user";

  return (
    <Box className={`${styles.row} ${isUser ? styles.userRow : styles.aiRow}`}>
      <Avatar className={styles.avatar}>
        {isUser ? <PersonRoundedIcon fontSize="small" /> : <SmartToyRoundedIcon fontSize="small" />}
      </Avatar>
      <Paper
        elevation={0}
        className={`${styles.bubble} ${isUser ? styles.userBubble : styles.aiBubble}`}
      >
        <Typography variant="body1" className={styles.content}>
          {message.content}
        </Typography>
        <div className={styles.meta}>
          <Typography variant="caption" color="text.secondary">
            {formatTime(message.createdAt)}
          </Typography>
          {message.status === "error" && (
            <Chip
              size="small"
              label="Не отправлено"
              color="error"
              icon={<ErrorOutlineRoundedIcon />}
              className={styles.errorChip}
            />
          )}
        </div>
      </Paper>
    </Box>
  );
};
