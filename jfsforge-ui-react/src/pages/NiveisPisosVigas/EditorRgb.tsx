import { useState, type KeyboardEvent } from "react";
import { canal, ehHex, paraHex, paraRgb, type Rgb } from "./cores";
import styles from "./SeletorDeCor.module.css";

type Props = {
  /** Cor de partida ("#RRGGBB"). */
  inicial: string;
  aoUsar: (cor: string) => void;
  aoCancelar: () => void;
};

const canais: { chave: keyof Rgb; rotulo: string }[] = [
  { chave: "r", rotulo: "R" },
  { chave: "g", rotulo: "G" },
  { chave: "b", rotulo: "B" },
];

/**
 * Editor de cor por R, G, B (0–255) ou hex, dentro do balão: não depende do seletor nativo do Windows (que fechava
 * junto com o balão). Enter usa a cor.
 */
export function EditorRgb({ inicial, aoUsar, aoCancelar }: Props) {
  const [rgb, setRgb] = useState<Rgb>(() => paraRgb(inicial));
  const [hex, setHex] = useState(() => paraHex(paraRgb(inicial)));

  const mudarCanal = (chave: keyof Rgb, texto: string) => {
    const novo = { ...rgb, [chave]: canal(texto) };
    setRgb(novo);
    setHex(paraHex(novo));
  };

  const mudarHex = (texto: string) => {
    setHex(texto);
    if (ehHex(texto)) setRgb(paraRgb(texto));
  };

  const usar = () => aoUsar(paraHex(rgb));
  const aoTeclar = (evento: KeyboardEvent) => {
    if (evento.key === "Enter") {
      evento.preventDefault();
      usar();
    }
  };

  return (
    <div className={styles.editor} onKeyDown={aoTeclar}>
      <div className={styles.linhaDoEditor}>
        <span className={styles.previaDaCor} style={{ background: paraHex(rgb) }} aria-hidden="true" />
        {canais.map(({ chave, rotulo }) => (
          <label key={chave} className={styles.canal}>
            {rotulo}
            <input
              type="number"
              min={0}
              max={255}
              value={rgb[chave]}
              onChange={(evento) => mudarCanal(chave, evento.target.value)}
              onFocus={(evento) => evento.target.select()}
              aria-label={`Canal ${rotulo} (0 a 255)`}
            />
          </label>
        ))}
      </div>
      <div className={styles.linhaDoEditor}>
        <label className={styles.canal}>
          Hex
          <input
            className={styles.hex}
            value={hex}
            maxLength={7}
            onChange={(evento) => mudarHex(evento.target.value)}
            onFocus={(evento) => evento.target.select()}
            aria-label="Cor em hexadecimal"
            aria-invalid={!ehHex(hex)}
          />
        </label>
        <button type="button" className={styles.botaoDoEditor} onClick={aoCancelar}>Cancelar</button>
        <button type="button" className={`${styles.botaoDoEditor} ${styles.usar}`} onClick={usar}>Usar</button>
      </div>
    </div>
  );
}
