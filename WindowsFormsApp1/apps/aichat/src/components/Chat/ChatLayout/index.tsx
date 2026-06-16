import type { ReactNode } from "react";
import { Paper } from "@mui/material";
import styles from "./index.module.css";

interface ChatLayoutProps {
  header: ReactNode;
  body: ReactNode;
  footer: ReactNode;
}

export const ChatLayout = ({ header, body, footer }: ChatLayoutProps) => {
  return (
    <Paper elevation={0} className={styles.root}>
      <div className={styles.header}>{header}</div>
      <div className={styles.body}>{body}</div>
      <div className={styles.footer}>{footer}</div>
    </Paper>
  );
};
