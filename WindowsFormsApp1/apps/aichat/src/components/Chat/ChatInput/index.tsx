import { useState } from "react";
import { Box, IconButton, TextField, Tooltip } from "@mui/material";
import SendRoundedIcon from "@mui/icons-material/SendRounded";
import styles from "./index.module.css";

interface ChatInputProps {
  disabled: boolean;
  onSend: (text: string) => boolean;
}

export const ChatInput = ({ disabled, onSend }: ChatInputProps) => {
  const [value, setValue] = useState("");

  const handleSend = () => {
    if (!value.trim()) return;
    const sent = onSend(value);
    if (sent) {
      setValue("");
    }
  };

  return (
    <Box className={styles.root}>
      <TextField
        multiline
        minRows={1}
        maxRows={4}
        placeholder="Введите команду для CAD"
        value={value}
        onChange={(event) => setValue(event.target.value)}
        onKeyDown={(event) => {
          if (event.key === "Enter" && !event.shiftKey) {
            event.preventDefault();
            handleSend();
          }
        }}
        disabled={disabled}
        className={styles.input}
      />
      <Tooltip title={disabled ? "Нет соединения" : "Отправить"}>
        <span>
          <IconButton
            color="primary"
            onClick={handleSend}
            disabled={disabled || !value.trim()}
            className={styles.sendButton}
          >
            <SendRoundedIcon />
          </IconButton>
        </span>
      </Tooltip>
    </Box>
  );
};
