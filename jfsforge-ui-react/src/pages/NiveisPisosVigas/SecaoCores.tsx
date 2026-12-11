import { useState } from "react";
import { Botao, Grupo } from "../../ui";
import { EditorRgb } from "./EditorRgb";
import styles from "./NiveisPisosVigas.module.css";

type Props = {
  cores: string[];
  coresDeFabrica: string[];
  aoMudar: (cores: string[]) => void;
  /** Quantos níveis o modelo tem agora (para dizer quantos ficam com cor aleatória). */
  quantosNiveis: number;
  /** Quantos níveis têm cor escolhida à mão (não gastam preferencial). */
  quantosEscolhidos: number;
  aoLimparEscolhidas: () => void;
};

/**
 * Seção "Cores preferenciais": a lista que os níveis usam na ordem (do mais alto para o mais baixo). Se houver mais
 * níveis do que cores, os que sobram ganham uma cor aleatória — sempre a mesma para a mesma cota.
 */
export function SecaoCores({ cores, coresDeFabrica, aoMudar, quantosNiveis, quantosEscolhidos, aoLimparEscolhidas }: Props) {
  /** Posição da cor aberta no editor R, G, B (null = nenhuma). */
  const [editando, setEditando] = useState<number | null>(null);
  const trocar = (indice: number, cor: string) => aoMudar(cores.map((atual, i) => (i === indice ? cor.toUpperCase() : atual)));
  const remover = (indice: number) => {
    setEditando(null);
    aoMudar(cores.filter((_, i) => i !== indice));
  };
  const subir = (indice: number) => {
    if (indice === 0) return;
    const nova = [...cores];
    [nova[indice - 1], nova[indice]] = [nova[indice], nova[indice - 1]];
    setEditando(null);
    aoMudar(nova);
  };
  const acrescentar = () => aoMudar([...cores, proximaSugestao(cores, coresDeFabrica)]);

  const precisam = Math.max(0, quantosNiveis - quantosEscolhidos);
  const aleatorias = Math.max(0, precisam - cores.length);

  return (
    <>
      <Grupo
        titulo="Cores preferenciais"
        descricao="Os níveis sem cor escolhida usam estas cores na ordem, do mais alto para o mais baixo. Clique numa cor para trocar (R, G, B ou hex); ← passa ela uma posição para a frente."
        selo={<span className={styles.resumoDasCores}>{cores.length} cor(es){aleatorias > 0 ? ` · ${aleatorias} nível(is) com cor aleatória` : ""}</span>}
      >
        <div className={styles.paleta}>
          {cores.map((cor, indice) => (
            <div key={indice} className={styles.corPreferencial}>
              <span className={styles.ordemDaCor}>{indice + 1}</span>
              <button
                type="button"
                className={`${styles.amostraGrande} ${editando === indice ? styles.amostraEmEdicao : ""}`}
                style={{ background: cor }}
                title={`Cor ${indice + 1}: ${cor}`}
                aria-label={`Trocar a cor ${indice + 1} (${cor})`}
                aria-expanded={editando === indice}
                onClick={() => setEditando(editando === indice ? null : indice)}
              />
              <div className={styles.acoesDaCor}>
                <button type="button" disabled={indice === 0} onClick={() => subir(indice)} title="Passar para a frente" aria-label={`Passar a cor ${indice + 1} para a frente`}>←</button>
                <button type="button" onClick={() => remover(indice)} title="Tirar da lista" aria-label={`Tirar a cor ${indice + 1}`}>×</button>
              </div>
            </div>
          ))}
          <button type="button" className={styles.acrescentarCor} onClick={acrescentar} aria-label="Acrescentar cor">+</button>
        </div>
        {editando !== null && editando < cores.length && (
          <div className={styles.editorDaPreferencial}>
            <span className={styles.resumoDasCores}>Cor {editando + 1}</span>
            <EditorRgb
              key={editando}
              inicial={cores[editando]}
              aoUsar={(cor) => {
                trocar(editando, cor);
                setEditando(null);
              }}
              aoCancelar={() => setEditando(null)}
            />
          </div>
        )}
        <div className={styles.rodapeDasCores}>
          <Botao variante="texto" onClick={() => { setEditando(null); aoMudar([...coresDeFabrica]); }}>Restaurar cores de fábrica</Botao>
          {cores.length > 0 && <Botao variante="texto" onClick={() => { setEditando(null); aoMudar([]); }}>Esvaziar (todas aleatórias)</Botao>}
        </div>
      </Grupo>

      <Grupo
        titulo="Cores escolhidas por nível"
        descricao="A cor trocada na tabela de níveis fica presa àquela cota e passa na frente das preferenciais."
      >
        <div className={styles.rodapeDasCores}>
          <span className={styles.resumoDasCores}>{quantosEscolhidos} nível(is) com cor escolhida</span>
          <Botao variante="secundario" disabled={quantosEscolhidos === 0} onClick={aoLimparEscolhidas}>Voltar todos às preferenciais</Botao>
        </div>
      </Grupo>
    </>
  );
}

/** Próxima cor de fábrica que ainda não está na lista; se todas estão, cinza médio. */
function proximaSugestao(cores: string[], coresDeFabrica: string[]) {
  const usadas = new Set(cores.map((cor) => cor.toUpperCase()));
  return coresDeFabrica.find((cor) => !usadas.has(cor.toUpperCase())) ?? "#808080";
}
