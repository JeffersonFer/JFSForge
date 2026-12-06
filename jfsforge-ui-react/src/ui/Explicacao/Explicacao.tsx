import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import styles from "./Explicacao.module.css";

const LARGURA = 320;
const MARGEM = 8;

/**
 * Ícone "?" que abre um balão com a explicação de um parâmetro. Use para tirar textos longos da tela: o rótulo fica
 * curto e quem tiver dúvida clica. Fecha com Esc, clicando fora, rolando a tela ou clicando de novo.
 * O balão usa posição fixa, então não é cortado por cards com overflow escondido.
 */
export function Explicacao(props: { titulo: string; children: ReactNode }) {
  const [posicao, setPosicao] = useState<{ left: number; top?: number; bottom?: number } | null>(null);
  const botaoRef = useRef<HTMLButtonElement>(null);
  const balaoRef = useRef<HTMLDivElement>(null);
  const id = useId();
  const aberto = posicao != null;

  function alternar() {
    if (aberto || !botaoRef.current) {
      setPosicao(null);
      return;
    }
    const caixa = botaoRef.current.getBoundingClientRect();
    const left = Math.min(Math.max(MARGEM, caixa.left - 12), window.innerWidth - LARGURA - MARGEM);
    // Abre para cima quando não há espaço embaixo.
    const cabeEmbaixo = window.innerHeight - caixa.bottom > 220;
    setPosicao(cabeEmbaixo ? { left, top: caixa.bottom + 6 } : { left, bottom: window.innerHeight - caixa.top + 6 });
  }

  useEffect(() => {
    if (!aberto) return;
    const fechar = () => setPosicao(null);
    const aoClicar = (evento: MouseEvent) => {
      const alvo = evento.target as Node;
      if (!botaoRef.current?.contains(alvo) && !balaoRef.current?.contains(alvo)) fechar();
    };
    const aoTeclar = (evento: KeyboardEvent) => {
      if (evento.key === "Escape") {
        fechar();
        botaoRef.current?.focus();
      }
    };
    document.addEventListener("mousedown", aoClicar);
    document.addEventListener("keydown", aoTeclar);
    window.addEventListener("resize", fechar);
    window.addEventListener("scroll", fechar, true);
    return () => {
      document.removeEventListener("mousedown", aoClicar);
      document.removeEventListener("keydown", aoTeclar);
      window.removeEventListener("resize", fechar);
      window.removeEventListener("scroll", fechar, true);
    };
  }, [aberto]);

  return (
    <>
      <button
        ref={botaoRef}
        type="button"
        className={`${styles.botao} ${aberto ? styles.aberto : ""}`}
        aria-label={`O que é: ${props.titulo}`}
        title={`O que é: ${props.titulo}`}
        aria-expanded={aberto}
        aria-controls={aberto ? id : undefined}
        onClick={alternar}
      >
        ?
      </button>
      {aberto && (
        <div ref={balaoRef} id={id} role="dialog" aria-label={props.titulo} className={styles.balao} style={{ ...posicao, width: LARGURA }}>
          <p className={styles.titulo}>{props.titulo}</p>
          <div className={styles.texto}>{props.children}</div>
        </div>
      )}
    </>
  );
}
