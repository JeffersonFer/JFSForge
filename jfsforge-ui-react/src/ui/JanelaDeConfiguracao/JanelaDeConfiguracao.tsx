import { useEffect, useRef, type ReactNode } from "react";
import { ParedeAnimada } from "../ParedeAnimada/ParedeAnimada";
import styles from "./JanelaDeConfiguracao.module.css";

export type ItemDeNavegacao<T extends string> = {
  id: T;
  titulo: string;
  /** erro: a seção tem valor inválido · alterado: a seção difere do padrão. */
  marca?: "erro" | "alterado";
  /** Trava a seção (fase ainda não liberada): o item fica apagado e com cadeado, sem abrir. */
  bloqueado?: boolean;
  /** Balão de ajuda ao lado do item (ex.: "Comece por aqui"). */
  balao?: string;
};

export type GrupoDeNavegacao<T extends string> = {
  titulo: string;
  /** Grupo de ajustes para especialistas (título em cor de atenção). */
  avancado?: boolean;
  itens: ItemDeNavegacao<T>[];
};

export type EstadoDoRodape = { tom: "salvo" | "naoSalvo" | "erro"; texto: string };

type Props<T extends string> = {
  titulo: string;
  subtitulo?: string;
  /** Selo à direita do cabeçalho (ex.: de onde vêm os valores). */
  selo?: ReactNode;
  /** Logo do plugin; sem ele, fica o espaço reservado. */
  logo?: ReactNode;
  /** Seções da navegação lateral; sem grupos, a janela não tem navegação (tarefa de uma tela só). */
  grupos?: GrupoDeNavegacao<T>[];
  itemAtual?: T;
  aoEscolher?: (id: T) => void;
  /** Legenda da marca "alterado" no pé da navegação. */
  legendaDoAlterado?: string;
  estado: EstadoDoRodape;
  /** Quando um processo está rodando: mostra a parede assentando + este texto no rodapé, no lugar do estado. */
  ocupado?: string;
  /** Botões do rodapé, da esquerda para a direita (o principal por último). */
  acoes: ReactNode;
  /** Diálogos e notificações, por cima de tudo. */
  sobreposicao?: ReactNode;
  children: ReactNode;
};

/**
 * Layout das janelas do plugin: cabeçalho com logo, navegação lateral por seções (opcional), conteúdo com rolagem e
 * rodapé com o estado e as ações. Cada seção abre no topo.
 */
export function JanelaDeConfiguracao<T extends string>(props: Props<T>) {
  const areaDoConteudo = useRef<HTMLElement>(null);
  const grupos = props.grupos ?? [];
  const temNavegacao = grupos.length > 0;

  useEffect(() => {
    areaDoConteudo.current?.scrollTo({ top: 0 });
  }, [props.itemAtual]);

  return (
    <div className={`temaJfs ${styles.janela}`}>
      <header className={styles.cabecalho}>
        {props.logo ?? <div className={styles.espacoDoLogo} aria-label="Espaço para o logo">logo</div>}
        <div className={styles.titulos}>
          <h1 className={styles.titulo}>{props.titulo}</h1>
          {props.subtitulo && <p className={styles.subtitulo}>{props.subtitulo}</p>}
        </div>
        {props.selo}
      </header>

      <div className={`${styles.corpo} ${temNavegacao ? "" : styles.corpoSemNavegacao}`}>
        {temNavegacao && <nav className={styles.navegacao} aria-label="Seções">
          {grupos.map((grupo) => (
            <div key={grupo.titulo} className={styles.grupoDeNavegacao}>
              <p className={`${styles.tituloDoGrupo} ${grupo.avancado ? styles.tituloAvancado : ""}`}>{grupo.titulo}</p>
              {grupo.itens.map((item) => (
                <button
                  key={item.id}
                  type="button"
                  disabled={item.bloqueado}
                  className={`${styles.item} ${item.id === props.itemAtual ? styles.itemAtivo : ""} ${item.bloqueado ? styles.itemBloqueado : ""}`}
                  aria-current={item.id === props.itemAtual ? "page" : undefined}
                  onClick={() => !item.bloqueado && props.aoEscolher?.(item.id)}
                >
                  <span>{item.titulo}</span>
                  {item.bloqueado && <span className={styles.cadeado} aria-hidden>🔒</span>}
                  {item.marca === "erro" && <span className={styles.marcaErro} title="Há valores inválidos nesta seção">!</span>}
                  {item.marca === "alterado" && <span className={styles.marcaAlterado} title={props.legendaDoAlterado} />}
                  {item.balao && <span className={styles.balao} role="status">{item.balao}</span>}
                </button>
              ))}
            </div>
          ))}
          {props.legendaDoAlterado && (
            <div className={styles.legenda}>
              <span className={styles.marcaAlterado} aria-hidden /> {props.legendaDoAlterado}
            </div>
          )}
        </nav>}

        <main className={styles.conteudo} ref={areaDoConteudo}>
          <div className={styles.conteudoInterno}>{props.children}</div>
        </main>
      </div>

      <footer className={styles.rodape}>
        {props.ocupado ? (
          <span className={styles.ocupado}>
            <ParedeAnimada compacta />
            {props.ocupado}
          </span>
        ) : (
          <span className={`${styles.estado} ${styles[props.estado.tom]}`}>{props.estado.texto}</span>
        )}
        <div className={styles.acoes}>{props.acoes}</div>
      </footer>

      {props.sobreposicao}
    </div>
  );
}

/** Tela de espera enquanto os dados chegam do Revit: só a mensagem (sem parede). */
export function JanelaCarregando({ texto }: { texto: string }) {
  return (
    <div className={`temaJfs ${styles.janela}`}>
      <div className={styles.carregando}>
        <span className={styles.textoCarregando}>{texto}</span>
      </div>
    </div>
  );
}

/** Tela de erro quando a leitura inicial do Revit falha — no lugar de ficar preso no carregamento. */
export function JanelaErro({ titulo, detalhe }: { titulo: string; detalhe?: string }) {
  return (
    <div className={`temaJfs ${styles.janela}`}>
      <div className={styles.carregando}>
        <div className={styles.blocoErro}>
          <span className={styles.erroTitulo}>{titulo}</span>
          {detalhe ? <span className={styles.erroDetalhe}>{detalhe}</span> : null}
        </div>
      </div>
    </div>
  );
}

/** Selo arredondado com ponto colorido. destaque: estado preferido · forte: estado normal · neutro: padrão. */
export function Selo(props: { tom: "destaque" | "forte" | "neutro"; dica?: string; children: ReactNode }) {
  return (
    <div className={`${styles.selo} ${styles["selo_" + props.tom]}`} title={props.dica}>
      <span className={styles.pontoDoSelo} aria-hidden />
      {props.children}
    </div>
  );
}

/** Divisória vertical entre grupos de botões do rodapé. */
export function SeparadorDeAcoes() {
  return <span className={styles.separador} aria-hidden />;
}
