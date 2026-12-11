import { useEffect, useRef } from "react";
import styles from "./ParedeAnimada.module.css";

/**
 * Parede de alvenaria (running bond) que se preenche assentando um bloco por vez — de baixo para cima,
 * esquerda→direita; ao encher, reinicia (laço). Feedback de progresso indeterminado (não indica porcentagem).
 * Fica solta (sem caixa em volta). Em prefers-reduced-motion não anima: já nasce cheia (estado estático).
 * Decorativa: o texto ao lado (JanelaCarregando / rodapé) é quem fala com o leitor de tela.
 */
export function ParedeAnimada({ compacta = false }: { compacta?: boolean }) {
  const fiadas = compacta ? 3 : 7;
  const porFiada = compacta ? 5 : 11;
  const bw = compacta ? 12 : 40;
  const bh = compacta ? 6 : 16;
  const g = compacta ? 2 : 4;
  const largura = porFiada * (bw + g) - g;
  const altura = fiadas * (bh + g) - g;

  // Posições na ordem de assentamento: fiada de baixo primeiro, cada fiada da esquerda para a direita.
  const posicoes: { x: number; y: number }[] = [];
  for (let c = 0; c < fiadas; c++) {
    const y = (fiadas - 1 - c) * (bh + g);
    const deslocada = c % 2 === 1;
    const off = deslocada ? -(bw + g) / 2 : 0;
    const quantos = porFiada + (deslocada ? 1 : 0); // fiada defasada ganha um bloco para fechar a ponta
    for (let i = 0; i < quantos; i++) posicoes.push({ x: off + i * (bw + g), y });
  }

  const area = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const blocos = Array.from(area.current?.children ?? []) as HTMLElement[];
    const semMovimento = window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;
    if (semMovimento) {
      blocos.forEach((b) => b.classList.add(styles.assentado));
      return;
    }
    let indice = 0;
    let timer = 0;
    const assentar = () => {
      if (indice < blocos.length) {
        blocos[indice].classList.add(styles.assentado);
        indice += 1;
        timer = window.setTimeout(assentar, 85);
      } else {
        // Parede cheia: segura um instante, limpa e recomeça.
        timer = window.setTimeout(() => {
          blocos.forEach((b) => b.classList.remove(styles.assentado));
          indice = 0;
          timer = window.setTimeout(assentar, 140);
        }, 850);
      }
    };
    timer = window.setTimeout(assentar, 150);
    return () => window.clearTimeout(timer);
  }, []);

  return (
    <div ref={area} className={styles.parede} style={{ width: largura, height: altura }} aria-hidden>
      {posicoes.map((p, idx) => (
        <span key={idx} className={styles.bloco} style={{ left: p.x, top: p.y, width: bw, height: bh }} />
      ))}
    </div>
  );
}
