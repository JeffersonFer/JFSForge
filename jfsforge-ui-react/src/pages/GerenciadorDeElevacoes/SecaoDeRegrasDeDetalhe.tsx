import { Aviso, Botao, BotaoIcone, Celula, EntradaDeTexto, Grupo, NotaDeRodape, Tabela, TituloDeColuna } from "../../ui";
import styles from "./GerenciadorDeElevacoes.module.css";
import { comoORevit } from "./regrasDeDetalhe";
import type { ElevacaoDeDetalhe, FiltroDeDetalhes } from "./tipos";


/**
 * Elevações de detalhe pelo nome: edita a lista de textos (as regras). Quem salva é a janela (botão do rodapé);
 * aqui só se muda a lista em edição (aoMudar(null) descarta). problema: o que impede salvar, se houver.
 */
export function SecaoDeRegrasDeDetalhe(props: {
  regras: string[];
  regrasSalvas: string[];
  detalhes: ElevacaoDeDetalhe[];
  filtro: FiltroDeDetalhes;
  problema: string | null;
  travado: boolean;
  aoMudar: (regras: string[] | null) => void;
}) {
  const { regras, regrasSalvas, detalhes, filtro, problema, travado, aoMudar } = props;
  const alteradas = regras !== regrasSalvas;

  return (
    <Grupo titulo="Elevações de detalhe"
      descricao={'Uma elevação cujo nome contém um destes textos é de detalhe: sai do conjunto em que estava, não é vinculada a parede, fica fora das etapas e das folhas, e o marcador dela fica vermelho nas plantas (filtro "JFS - Elevações de detalhe", apagado sozinho quando não houver mais nenhuma). Ex.: com "detalhe", "01 detalhe" e "Detalhe de reforços" são; com "det", também "DET-02". Renomeada sem o texto, volta a ser uma elevação comum. As novas ainda passam pela conferência.'}>
      <Aviso tom="atencao" titulo="TEXTO NO NOME: escreva exatamente como no nome da vista">
        Acentos, espaços e hífens contam: "detalhe" não pega "Detalhé" nem "deta lhe". Maiúsculas e minúsculas não contam
        ("detalhe" pega "DETALHE"), igual ao filtro "contém" do Revit que pinta os marcadores.
      </Aviso>
      <Tabela>
        <thead>
          <tr>
            <TituloDeColuna ajuda="O texto procurado no nome da elevação">Texto no nome</TituloDeColuna>
            <TituloDeColuna ajuda="Elevações do projeto que são detalhe por esta regra">Elevações</TituloDeColuna>
            <TituloDeColuna rotuloAcessivel="Ações" />
          </tr>
        </thead>
        <tbody>
          {regras.length === 0 ? (
            <tr><Celula><span className={styles.apagado}>Nenhuma regra: só as marcadas com "É detalhe" são de detalhe.</span></Celula><Celula /><Celula /></tr>
          ) : regras.map((regra, indice) => (
            <tr key={indice}>
              <Celula>
                <div className={`${styles.prefixo} ${regrasSalvas[indice] !== regra ? styles.alterado : ""}`}>
                  <EntradaDeTexto valor={regra} invalida={!regra.trim()} rotuloAcessivel={`Regra ${indice + 1}`}
                    aoMudar={(texto) => aoMudar(regras.map((item, i) => (i === indice ? texto : item)))} />
                </div>
              </Celula>
              <Celula>
                {regrasSalvas.includes(regra)
                  ? detalhes.filter((elevacao) => elevacao.regra !== null && comoORevit(elevacao.regra) === comoORevit(regra)).length
                  : <span className={styles.apagado}>—</span>}
              </Celula>
              <Celula>
                <BotaoIcone rotulo="Apagar a regra" tom="perigo" disabled={travado}
                  onClick={() => aoMudar(regras.filter((_, i) => i !== indice))}>
                  ✕
                </BotaoIcone>
              </Celula>
            </tr>
          ))}
        </tbody>
      </Tabela>
      <div className={styles.barra}>
        <Botao variante="secundario" disabled={travado} onClick={() => aoMudar([...regras, ""])}>+ Nova regra</Botao>
        {alteradas && (
          <Botao variante="texto" disabled={travado} onClick={() => aoMudar(null)}>Descartar alterações</Botao>
        )}
      </div>
      {problema && <p className={`${styles.vazio} ${styles.dica}`}>{problema}</p>}
      <NotaDeRodape>
        {filtro.problema
          ?? (filtro.ativo
            ? `Filtro "JFS - Elevações de detalhe" ativo em ${filtro.vistas} planta(s)/modelo(s) de vista.`
            : 'Sem filtro "JFS - Elevações de detalhe": nenhuma elevação de detalhe pelo nome no projeto.')}
        {" "}Ao salvar, a elevação de um conjunto que passar a ser detalhe sai dele (o conjunto fica sem elevação).
      </NotaDeRodape>
    </Grupo>
  );
}
