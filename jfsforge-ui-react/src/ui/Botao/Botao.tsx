import type { ButtonHTMLAttributes } from "react";
import styles from "./Botao.module.css";

type Props = ButtonHTMLAttributes<HTMLButtonElement> & {
  /**
   * primario: a ação principal (uma por tela) · secundario: ações alternativas · texto: ações discretas ·
   * refazer: ação que desfaz e refaz algo já feito (ex.: reprocessar), em âmbar para não ser confundida com a primeira vez.
   */
  variante?: "primario" | "secundario" | "texto" | "refazer";
};

export function Botao({ variante = "secundario", className, type = "button", ...props }: Props) {
  return <button type={type} className={`${styles.botao} ${styles[variante]} ${className ?? ""}`} {...props} />;
}
