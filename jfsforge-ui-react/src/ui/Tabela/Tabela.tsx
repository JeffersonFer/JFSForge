import type { ReactNode } from "react";
import styles from "./Tabela.module.css";

/** Tabela compacta num cartão com rolagem horizontal. Use TituloDeColuna, TituloDeLinha e Celula dentro dela. */
export function Tabela({ children }: { children: ReactNode }) {
  return (
    <div className={styles.rolagem}>
      <table className={styles.tabela}>{children}</table>
    </div>
  );
}

/** Título de coluna; a ajuda aparece ao passar o mouse. */
export function TituloDeColuna(props: { ajuda?: string; centro?: boolean; rotuloAcessivel?: string; children?: ReactNode }) {
  return (
    <th scope="col" title={props.ajuda} aria-label={props.rotuloAcessivel} className={props.centro ? styles.centro : undefined}>
      {props.children}
    </th>
  );
}

/** Primeira célula da linha, em destaque (ex.: a peça). */
export function TituloDeLinha({ children }: { children: ReactNode }) {
  return <th scope="row" className={styles.tituloDeLinha}>{children}</th>;
}

export function Celula(props: { centro?: boolean; children?: ReactNode }) {
  return <td className={props.centro ? styles.centro : undefined}>{props.children}</td>;
}

/** Conteúdo que só aparece com o mouse sobre a linha (ou com foco), para ações secundárias da célula. */
export function SoAoPassarOMouse({ children }: { children: ReactNode }) {
  return <span className={styles.soAoPassarOMouse}>{children}</span>;
}
