import {
  Box,
  Button,
  Chip,
  CssBaseline,
  Stack,
  ThemeProvider,
  Typography,
  createTheme,
} from "@mui/material";
import RefreshRoundedIcon from "@mui/icons-material/RefreshRounded";
import { ChatLayout } from "./ChatLayout";
import { ChatInput } from "./ChatInput";
import { MessageList } from "./MessageList";
import { LoadingScreen } from "./LoadingScreen";
import { useChatWebSocket } from "./useChatWebSocket";
import styles from "./index.module.css";

const WS_URL = import.meta.env.VITE_WS_ADRESS;

const statusLabelMap = {
  connecting: "Подключение",
  reconnecting: "Переподключение",
  open: "Онлайн",
  closed: "Оффлайн",
  error: "Ошибка",
};

const statusColorMap = {
  connecting: "warning",
  reconnecting: "warning",
  open: "success",
  closed: "default",
  error: "error",
} as const;

export const Chat = () => {
  const { messages, status, error, sendMessage, reconnect, isWaiting } =
    useChatWebSocket(WS_URL);
  const isConnecting = status === "connecting" || status === "reconnecting";
  const canSend = status === "open";
  const theme = createTheme({
    palette: {
      mode: "dark",
      primary: {
        main: "#38bdf8",
      },
      background: {
        default: "#0b1020",
        paper: "#0f172a",
      },
      text: {
        primary: "#e2e8f0",
        secondary: "#94a3b8",
      },
    },
    shape: {
      borderRadius: 12,
    },
    typography: {
      fontFamily: "\"Manrope\", \"Segoe UI\", system-ui, sans-serif",
    },
  });

  return (
    <ThemeProvider theme={theme}>
      <Box className={styles.root}>
        <CssBaseline />
        <ChatLayout
          header={
            <Stack direction={{ xs: "column", sm: "row" }} spacing={2} className={styles.header}>
              <Box className={styles.headerLeft}>
                <Typography variant="h5">CAD AI Команды</Typography>
                <Typography variant="body2" color="text.secondary">
                  Отправляйте текстовые инструкции для плагина.
                </Typography>
              </Box>
              <Stack direction="row" spacing={1} className={styles.headerRight}>
                <Chip
                  label={statusLabelMap[status]}
                  color={statusColorMap[status]}
                  variant={status === "open" ? "filled" : "outlined"}
                />
                <Button
                  size="small"
                  variant="outlined"
                  startIcon={<RefreshRoundedIcon />}
                  onClick={reconnect}
                >
                  Переподключить
                </Button>
              </Stack>
            </Stack>
          }
          body={
            <Box className={styles.body}>
              <MessageList messages={messages} isWaiting={isWaiting} />
              {error && (
                <Typography variant="caption" color="error" className={styles.error}>
                  {error}
                </Typography>
              )}
            </Box>
          }
          footer={<ChatInput disabled={!canSend} onSend={sendMessage} />}
        />
        <LoadingScreen
          open={isConnecting}
          title="Подключаемся к CAD AI"
          description="Ожидаем связь с локальным WebSocket-сервером."
        />
      </Box>
    </ThemeProvider>
  );
};
