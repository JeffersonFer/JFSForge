import type { ReactNode } from "react";
import styles from "./Aviso.module.css";

/** Caixa de aviso dentro do conteúdo. informacao: contexto útil · atencao: cuidado antes de mexer. */
export function Aviso(props: { tom: "informacao" | "atencao"; titulo?: string; children: ReactNode }) {
  return (
    <div className={`${styles.aviso} ${styles[props.tom]}`} role="note">
      <span className={styles.icone} aria-hidden>{props.tom === "atencao" ? "!" : "i"}</span>
      <div>
        {props.titulo && <strong className={styles.titulo}>{props.titulo}</strong>}
        <div className={styles.texto}>{props.children}</div>
      </div>
    </div>
  );
}

/** Nota pequena embaixo de um bloco (ex.: legenda de tabela). */
export function NotaDeRodape({ children }: { children: ReactNode }) {
  return <p className={styles.notaDeRodape}>{children}</p>;
}
