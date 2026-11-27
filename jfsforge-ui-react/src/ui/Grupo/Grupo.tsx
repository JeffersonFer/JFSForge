import type { ReactNode } from "react";
import styles from "./Grupo.module.css";

/** Cartão que agrupa campos relacionados, com título e descrição opcionais. Os campos ficam separados por linhas. */
export function Grupo(props: { titulo?: string; descricao?: string; children: ReactNode }) {
  return (
    <section className={styles.grupo}>
      {props.titulo && <h3 className={styles.titulo}>{props.titulo}</h3>}
      {props.descricao && <p className={styles.descricao}>{props.descricao}</p>}
      <div className={styles.corpo}>{props.children}</div>
    </section>
  );
}

/** Título e descrição no topo de uma seção. */
export function CabecalhoDeSecao(props: { titulo: string; descricao: string }) {
  return (
    <header className={styles.cabecalhoDeSecao}>
      <h2 className={styles.tituloDeSecao}>{props.titulo}</h2>
      <p className={styles.descricaoDeSecao}>{props.descricao}</p>
    </header>
  );
}

/** Título pequeno em caixa alta, para separar blocos dentro de uma seção. */
export function TituloDeBloco({ children }: { children: ReactNode }) {
  return <h3 className={styles.tituloDeBloco}>{children}</h3>;
}
