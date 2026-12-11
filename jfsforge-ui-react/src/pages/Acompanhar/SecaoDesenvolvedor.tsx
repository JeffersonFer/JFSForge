import { Botao, Celula, Grupo, Tabela, TituloDeColuna } from "../../ui";
import type { LeituraDeParede } from "./tipos";
import styles from "./Acompanhar.module.css";

/* ---------------------------------------------------------------------------
 * Seção "Desenvolvedor": ferramentas de debug. Cada uma só lê o modelo e grava
 * um arquivo para levar à conversa de desenvolvimento.
 *   Ler parede — tudo o que está em volta de uma parede (blocos por fiada, aço,
 *   graute, portas, janelas, vizinhas, parâmetros, fluxo e avisos) num JSON.
 *   Ler várias paredes — o mesmo para muitas paredes (um projeto) num JSON só.
 * ------------------------------------------------------------------------- */

type Props = {
  leituras: LeituraDeParede[];
  lendo: boolean;
  aoLerParede: () => void;
  aoLerParedes: () => void;
  aoAbrir: (arquivo: string) => void;
};

export function SecaoDesenvolvedor({ leituras, lendo, aoLerParede, aoLerParedes, aoAbrir }: Props) {
  const copiar = (arquivo: string) => navigator.clipboard?.writeText(arquivo).catch(() => undefined);

  return (
    <>
      <Grupo
        titulo="Ler parede"
        descricao="Grava num arquivo tudo o que está em volta de uma parede, com as posições medidas no eixo dela. Usa a parede selecionada; sem seleção, clique numa parede no Revit (Esc cancela). “Ler várias paredes” grava as selecionadas (ou as que você escolher e Concluir) num arquivo só, para mandar um projeto inteiro."
        selo={
          <>
          <Botao variante="primario" disabled={lendo} onClick={aoLerParede}>
            {lendo ? "Clique numa parede…" : "Ler parede"}
          </Botao>
          <Botao variante="secundario" disabled={lendo} onClick={aoLerParedes}>
            {lendo ? "Lendo…" : "Ler várias paredes"}
          </Botao>
          </>
        }
      >
        {leituras.length === 0 ? (
          <p className={styles.vazio}>Nenhuma leitura nesta sessão.</p>
        ) : (
          <Tabela>
            <thead>
              <tr>
                <TituloDeColuna>Leitura</TituloDeColuna>
                <TituloDeColuna>Arquivo</TituloDeColuna>
                <TituloDeColuna centro>{""}</TituloDeColuna>
              </tr>
            </thead>
            <tbody>
              {leituras.map((leitura) => (
                <tr key={leitura.arquivo}>
                  <Celula>{leitura.resumo}</Celula>
                  <Celula><span className={styles.caminho}>{leitura.arquivo}</span></Celula>
                  <Celula centro>
                    <span className={styles.acoesDaLeitura}>
                      <Botao variante="texto" onClick={() => copiar(leitura.arquivo)}>Copiar caminho</Botao>
                      <Botao variante="texto" onClick={() => aoAbrir(leitura.arquivo)}>Mostrar na pasta</Botao>
                    </span>
                  </Celula>
                </tr>
              ))}
            </tbody>
          </Tabela>
        )}
      </Grupo>
    </>
  );
}
