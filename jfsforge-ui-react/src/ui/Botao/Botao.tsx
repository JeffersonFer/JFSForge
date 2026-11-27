import type { ButtonHTMLAttributes } from "react";
import styles from "./Botao.module.css";

type Props = ButtonHTMLAttributes<HTMLButtonElement> & {
  /** primario: a ação principal (uma por tela) · secundario: ações alternativas · texto: ações discretas. */
  variante?: "primario" | "secundario" | "texto";
};

export function Botao({ variante = "secundario", className, type = "button", ...props }: Props) {
  return <button type={type} className={`${styles.botao} ${styles[variante]} ${className ?? ""}`} {...props} />;
}
