import { Backdrop, CircularProgress, Typography } from "@mui/material";
import styles from "./index.module.css";

interface LoadingScreenProps {
  open: boolean;
  title: string;
  description?: string;
}

export const LoadingScreen = ({ open, title, description }: LoadingScreenProps) => {
  return (
    <Backdrop open={open} className={styles.backdrop}>
      <div className={styles.content}>
        <CircularProgress color="inherit" />
        <Typography variant="h6">{title}</Typography>
        {description && (
          <Typography variant="body2" color="text.secondary">
            {description}
          </Typography>
        )}
      </div>
    </Backdrop>
  );
};
