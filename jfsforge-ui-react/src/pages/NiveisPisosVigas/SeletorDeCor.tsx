import { useEffect, useRef, useState } from "react";
import { EditorRgb } from "./EditorRgb";
import styles from "./SeletorDeCor.module.css";

type Props = {
  /** null = não colorir. */
  cor: string | null;
  /** Cores preferenciais, oferecidas primeiro. */
  preferenciais: string[];
  aoEscolher: (cor: string | null) => void;
  rotulo: string;
};

type Posicao = { x: number; y: number; acima: boolean };

/** Altura do balão com o editor RGB aberto, para decidir se abre para baixo ou para cima (e o editor caber). */
const ALTURA_DO_BALAO = 240;
const DISTANCIA_DA_AMOSTRA = 6;

/**
 * Amostra de cor que, ao clicar, abre as cores preferenciais para escolher com um clique, "Outra cor…" (editor
 * por R, G, B ou hex) e "Não colorir". Fecha com Esc, clicando fora, rolando a tela ou ao escolher.
 */
export function SeletorDeCor({ cor, preferenciais, aoEscolher, rotulo }: Props) {
  const [posicao, setPosicao] = useState<Posicao | null>(null);
  const [editando, setEditando] = useState(false);
  const area = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const aberto = posicao !== null;

  useEffect(() => {
    if (!aberto) return;
    const fechar = () => {
      setPosicao(null);
      setEditando(false);
    };
    const aoClicarFora = (evento: MouseEvent) => {
      if (!area.current?.contains(evento.target as Node)) fechar();
    };
    const aoTeclar = (evento: KeyboardEvent) => {
      if (evento.key === "Escape") fechar();
    };
    document.addEventListener("mousedown", aoClicarFora);
    document.addEventListener("keydown", aoTeclar);
    // Rolou ou mudou o tamanho: o balão ficaria solto da amostra.
    window.addEventListener("scroll", fechar, true);
    window.addEventListener("resize", fechar);
    return () => {
      document.removeEventListener("mousedown", aoClicarFora);
      document.removeEventListener("keydown", aoTeclar);
      window.removeEventListener("scroll", fechar, true);
      window.removeEventListener("resize", fechar);
    };
  }, [aberto]);

  const alternar = () => {
    setEditando(false);
    setPosicao(aberto || !botao.current ? null : posicaoAbaixoOuAcima(botao.current));
  };

  const escolher = (nova: string | null) => {
    aoEscolher(nova?.toUpperCase() ?? null);
    setPosicao(null);
    setEditando(false);
  };

  return (
    <div className={styles.seletorDeCor} ref={area}>
      <button
        ref={botao}
        type="button"
        className={`${styles.amostra} ${cor === null ? styles.semCor : ""}`}
        style={cor === null ? undefined : { background: cor }}
        title={cor === null ? `${rotulo}: não colorir` : rotulo}
        aria-label={rotulo}
        aria-expanded={aberto}
        onClick={alternar}
      />
      {posicao && (
        <div
          className={styles.balao}
          style={{ left: posicao.x, top: posicao.y, transform: `translate(-50%, ${posicao.acima ? "-100%" : "0"})` }}
          role="dialog"
          aria-label={rotulo}
        >
          {preferenciais.length > 0 ? (
            <div className={styles.grade}>
              {preferenciais.map((preferencial, indice) => (
                <button
                  key={`${indice}-${preferencial}`}
                  type="button"
                  className={`${styles.corDaGrade} ${preferencial.toUpperCase() === cor?.toUpperCase() ? styles.corAtual : ""}`}
                  style={{ background: preferencial }}
                  title={`Cor preferencial ${indice + 1}: ${preferencial}`}
                  aria-label={`Cor preferencial ${indice + 1}`}
                  onClick={() => escolher(preferencial)}
                />
              ))}
            </div>
          ) : (
            <p className={styles.semPreferenciais}>Sem cores preferenciais.</p>
          )}
          {editando ? (
            <EditorRgb inicial={cor ?? "#808080"} aoUsar={escolher} aoCancelar={() => setEditando(false)} />
          ) : (
            <button type="button" className={styles.outraCor} onClick={() => setEditando(true)}>Outra cor…</button>
          )}
          <button
            type="button"
            className={`${styles.naoColorir} ${cor === null ? styles.naoColorirAtivo : ""}`}
            onClick={() => escolher(null)}
          >
            <span className={`${styles.amostraPequena} ${styles.semCor}`} aria-hidden="true" />
            Não colorir
          </button>
        </div>
      )}
    </div>
  );
}

/** Abaixo da amostra; acima, se embaixo não couber. */
function posicaoAbaixoOuAcima(amostra: HTMLElement): Posicao {
  const caixa = amostra.getBoundingClientRect();
  const acima = caixa.bottom + ALTURA_DO_BALAO > window.innerHeight && caixa.top > ALTURA_DO_BALAO;
  return {
    x: caixa.left + caixa.width / 2,
    y: acima ? caixa.top - DISTANCIA_DA_AMOSTRA : caixa.bottom + DISTANCIA_DA_AMOSTRA,
    acima,
  };
}
