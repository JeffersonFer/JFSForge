import type { ButtonHTMLAttributes } from "react";
import styles from "./BotaoIcone.module.css";

type Props = ButtonHTMLAttributes<HTMLButtonElement> & {
  /** Texto do botão para leitores de tela e dica ao passar o mouse (obrigatório: o botão só tem ícone). */
  rotulo: string;
  /** destaque: ação sugerida (ex.: voltar à fábrica) · discreto: ação secundária · perigo: ação destrutiva no hover. */
  tom?: "destaque" | "discreto" | "perigo";
  pequeno?: boolean;
};

export function BotaoIcone({ rotulo, tom = "discreto", pequeno, className, type = "button", ...props }: Props) {
  return (
    <button
      type={type}
      title={rotulo}
      aria-label={rotulo}
      className={`${styles.botaoIcone} ${styles[tom]} ${pequeno ? styles.pequeno : ""} ${className ?? ""}`}
      {...props}
    />
  );
}

/** Espaço do mesmo tamanho do botão, para alinhar colunas quando o botão não aparece. */
export function EspacoDeBotaoIcone({ pequeno }: { pequeno?: boolean }) {
  return <span className={`${styles.espaco} ${pequeno ? styles.pequeno : ""}`} aria-hidden />;
}
