import { Box, Chip } from "@mui/material";
import HourglassTopRoundedIcon from "@mui/icons-material/HourglassTopRounded";
import CloudUploadRoundedIcon from "@mui/icons-material/CloudUploadRounded";
import AutoAwesomeRoundedIcon from "@mui/icons-material/AutoAwesomeRounded";
import WarningAmberRoundedIcon from "@mui/icons-material/WarningAmberRounded";
import CheckCircleRoundedIcon from "@mui/icons-material/CheckCircleRounded";
import type { ReactElement } from "react";
import type { ChatMessage } from "../types";
import styles from "./index.module.css";

interface StatusItemProps {
  message: ChatMessage;
}

const STATUS_META: Record<
  string,
  { label: string; color: "default" | "success" | "warning" | "error"; icon: ReactElement }
> = {
  connected: {
    label: "Соединение установлено",
    color: "success",
    icon: <CheckCircleRoundedIcon fontSize="small" />,
  },
  thinking: {
    label: "Думаю над запросом",
    color: "default",
    icon: <HourglassTopRoundedIcon fontSize="small" />,
  },
  exporting_scene: {
    label: "Экспортирую сцену",
    color: "warning",
    icon: <AutoAwesomeRoundedIcon fontSize="small" />,
  },
  sending_to_ai: {
    label: "Отправляю в ИИ",
    color: "default",
    icon: <CloudUploadRoundedIcon fontSize="small" />,
  },
  error: {
    label: "Ошибка",
    color: "error",
    icon: <WarningAmberRoundedIcon fontSize="small" />,
  },
};

const getStatusView = (message: ChatMessage) => {
  const key = message.statusCode ?? "";
  if (key && STATUS_META[key]) return STATUS_META[key];
  return {
    label: message.content || (key ? `Статус: ${key}` : "Статус обновлен"),
    color: "default" as const,
    icon: <HourglassTopRoundedIcon fontSize="small" />,
  };
};

export const StatusItem = ({ message }: StatusItemProps) => {
  const view = getStatusView(message);

  return (
    <Box className={styles.row}>
      <Chip
        label={view.label}
        icon={view.icon}
        color={view.color}
        size="small"
        className={styles.chip}
      />
    </Box>
  );
};
