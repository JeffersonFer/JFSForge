import { useId, useState } from "react";
import {
  Aviso, Botao, BotaoIcone, Campo, Celula, EntradaNumerica, Grupo, Interruptor, NotaDeRodape, Selecao, Tabela, TituloDeColuna,
} from "../../ui";
import styles from "./GerenciadorDeElevacoes.module.css";
import type { ConfiguracaoDasFolhas, Folhas, FormatoDeFolha, MensagemParaORevit } from "./tipos";

type Medida = Exclude<keyof ConfiguracaoDasFolhas, "quantitativo" | "alinharPeloNivel" | "tipoDoTitulo" | "tituloHorizontalPct" | "tituloVerticalPct">;
type Posicao = "tituloHorizontalPct" | "tituloVerticalPct";

const margens: { chave: Medida; rotulo: string; ajuda: string }[] = [
  { chave: "margemEsquerdaCm", rotulo: "Margem esquerda", ajuda: "Da borda esquerda do carimbo até a primeira vista." },
  { chave: "margemDireitaCm", rotulo: "Margem direita", ajuda: "Da borda direita até a vista mais à direita." },
  { chave: "margemSuperiorCm", rotulo: "Margem de cima", ajuda: "Da borda de cima até a primeira linha." },
  { chave: "margemInferiorCm", rotulo: "Margem de baixo", ajuda: "Da borda de baixo até a última linha." },
  { chave: "espacamentoHorizontalCm", rotulo: "Espaço horizontal", ajuda: "Entre as crops das vistas de uma linha." },
  { chave: "espacamentoVerticalCm", rotulo: "Espaço vertical", ajuda: "Entre as linhas: do pé das crops de uma ao topo das crops da de baixo." },
];
const posicoes: { chave: Posicao; rotulo: string; ajuda: string }[] = [
  { chave: "tituloHorizontalPct", rotulo: "Título na horizontal", ajuda: "Do centro da crop: negativo vai para a esquerda, positivo para a direita; 100% = borda direita." },
  { chave: "tituloVerticalPct", rotulo: "Título na vertical", ajuda: "Do centro da crop: negativo vai para baixo, positivo para cima; 100% = borda de cima." },
];
const carimbo: { chave: Medida; rotulo: string; ajuda: string }[] = [
  { chave: "carimboLarguraCm", rotulo: "Largura do carimbo", ajuda: "A partir da borda direita da folha." },
  { chave: "carimboAlturaCm", rotulo: "Altura do carimbo", ajuda: "A partir da borda de baixo da folha." },
];
const medidas: Medida[] = [...margens, ...carimbo].map(({ chave }) => chave).concat("quantitativoLarguraCm");

const valida = (valor: number) => valor >= 0 && valor <= 200;
const LIMITE_DO_TITULO = 1000;
const posicaoValida = (valor: number) => Math.abs(valor) <= LIMITE_DO_TITULO;
const iguais = (a: ConfiguracaoDasFolhas, b: ConfiguracaoDasFolhas) =>
  a.quantitativo === b.quantitativo && a.alinharPeloNivel === b.alinharPeloNivel && a.tipoDoTitulo === b.tipoDoTitulo
  && medidas.every((chave) => a[chave] === b[chave]) && posicoes.every(({ chave }) => a[chave] === b[chave]);
const cm = (valor: number) => valor.toLocaleString("pt-BR", { maximumFractionDigits: 1 });

/**
 * Folhas de elevações: a folha inicial (criada pelo usuário no Revit) dá o número e o nome; os formatos incluídos são
 * os carimbos que podem ser usados (o maior enche as folhas, a última reduz para o menor que cabe o resto). O
 * Organizar refaz as folhas com elevações a partir da inicial — reaproveita, troca o carimbo, cria as que faltam e
 * apaga as que sobram — depois de uma prévia. As folhas são lidas do modelo a cada abertura.
 */
export function SecaoDeFolhas(props: {
  folhas: Folhas;
  travado: boolean;
  ocupado: string | null;
  pedir: (mensagem: MensagemParaORevit, rotulo: string) => void;
}) {
  const { folhas, travado, pedir } = props;
  /** Medidas em edição, ainda não salvas; null = iguais às do projeto. */
  const [editada, setEditada] = useState<ConfiguracaoDasFolhas | null>(null);
  const [aIncluir, setAIncluir] = useState(0);
  const idDaInicial = useId();
  const configuracao = editada ?? folhas.configuracao;
  const alterada = editada !== null && !iguais(editada, folhas.configuracao);
  const todasValidas = medidas.every((chave) => valida(configuracao[chave])) && posicoes.every(({ chave }) => posicaoValida(configuracao[chave]));
  const idDoTitulo = useId();
  const tituloSumiu = configuracao.tipoDoTitulo !== null && !folhas.titulos.some((tipo) => tipo.id === configuracao.tipoDoTitulo);
  const totalNasFolhas = folhas.detectadas.reduce((total, folha) => total + folha.elevacoes.length, 0);
  const incluidos = new Set(folhas.formatos.map((formato) => formato.id));
  const disponiveis = folhas.carimbos.filter((tipo) => !incluidos.has(tipo.id));
  const escolhido = disponiveis.some((tipo) => tipo.id === aIncluir) ? aIncluir : (disponiveis[0]?.id ?? 0);
  const areaUtil = (formato: FormatoDeFolha) => ({
    largura: formato.larguraCm - configuracao.margemEsquerdaCm - configuracao.margemDireitaCm,
    altura: formato.alturaCm - configuracao.margemSuperiorCm - configuracao.margemInferiorCm,
  });

  const campo = ({ chave, rotulo, ajuda }: { chave: Medida; rotulo: string; ajuda: string }) => (
    <Campo key={chave} rotulo={rotulo} ajuda={ajuda} alterado={configuracao[chave] !== folhas.configuracao[chave]}
      erro={valida(configuracao[chave]) ? undefined : "Use de 0 a 200 cm."}>
      <EntradaNumerica valor={configuracao[chave]} unidade="cm" invalida={!valida(configuracao[chave])}
        aoMudar={(valor) => setEditada({ ...configuracao, [chave]: valor })} />
    </Campo>
  );

  const posicao = ({ chave, rotulo, ajuda }: { chave: Posicao; rotulo: string; ajuda: string }) => (
    <Campo key={chave} rotulo={rotulo} ajuda={ajuda} alterado={configuracao[chave] !== folhas.configuracao[chave]}
      erro={posicaoValida(configuracao[chave]) ? undefined : `Use de -${LIMITE_DO_TITULO} a ${LIMITE_DO_TITULO} %.`}>
      <EntradaNumerica valor={configuracao[chave]} unidade="%" invalida={!posicaoValida(configuracao[chave])}
        aoMudar={(valor) => setEditada({ ...configuracao, [chave]: valor })} />
    </Campo>
  );

  return (
    <>
      <Grupo titulo="Folha inicial"
        descricao="Crie no Revit a primeira folha de elevações, com o número, e escolha ela aqui. As folhas novas recebem o nome dela e o próximo número livre (EL-01 → EL-02). A numeração das folhas fica com você: pode renumerar depois.">
        <Campo rotulo="Folha inicial" idDoControle={idDaInicial}>
          <Selecao id={idDaInicial} invalida={folhas.inicial === null}
            opcoes={[
              ...(folhas.inicial === null ? [{ valor: 0, rotulo: folhas.opcoes.length ? "Escolha a folha…" : "Nenhuma folha no projeto" }] : []),
              ...folhas.opcoes.map((folha) => ({ valor: folha.id, rotulo: folha.rotulo })),
            ]}
            valor={folhas.inicial ?? 0}
            aoMudar={(folha) => folha && !travado && pedir({ tipo: "escolherFolhaInicial", folha }, "Escolhendo a folha inicial")} />
        </Campo>
      </Grupo>

      <Grupo titulo={`Formatos de folha (${folhas.formatos.length})`}
        descricao="Os carimbos que as folhas de elevações podem usar. O Organizar enche as folhas com o maior; a última reduz para o menor formato em que cabe o que sobrou. Nas folhas reaproveitadas, o carimbo é trocado pelo formato da vez.">
        {folhas.formatos.length > 0 && (
          <Tabela>
            <thead>
              <tr>
                <TituloDeColuna>Formato</TituloDeColuna>
                <TituloDeColuna ajuda="Medido no carimbo quando foi incluído">Tamanho</TituloDeColuna>
                <TituloDeColuna ajuda="Tamanho menos as margens (o quadro do carimbo também fica livre)">Área útil</TituloDeColuna>
                <TituloDeColuna rotuloAcessivel="Ações" />
              </tr>
            </thead>
            <tbody>
              {folhas.formatos.map((formato, indice) => {
                const area = areaUtil(formato);
                return (
                  <tr key={formato.id}>
                    <Celula>
                      {formato.nome}
                      {indice === 0 && <> <span className={`${styles.situacao} ${styles.ok}`} title="Enche as folhas">maior</span></>}
                      {!formato.existe && <> <span className={`${styles.situacao} ${styles.erro}`}>apagado do projeto</span></>}
                    </Celula>
                    <Celula>{cm(formato.larguraCm)} × {cm(formato.alturaCm)} cm</Celula>
                    <Celula>
                      {area.largura > 1 && area.altura > 1
                        ? `${cm(area.largura)} × ${cm(area.altura)} cm`
                        : <span className={`${styles.situacao} ${styles.erro}`}>sem área</span>}
                    </Celula>
                    <Celula>
                      <BotaoIcone rotulo={`Excluir ${formato.nome} dos formatos`} disabled={travado}
                        onClick={() => pedir({ tipo: "excluirFormatoDeFolha", formato: formato.id }, "Excluindo o formato")}>
                        ×
                      </BotaoIcone>
                    </Celula>
                  </tr>
                );
              })}
            </tbody>
          </Tabela>
        )}
        <div className={styles.barra}>
          {disponiveis.length > 0 ? (
            <>
              <Selecao rotuloAcessivel="Carimbo a incluir" valor={escolhido}
                opcoes={disponiveis.map((tipo) => ({ valor: tipo.id, rotulo: tipo.nome }))} aoMudar={setAIncluir} />
              <Botao disabled={travado || !escolhido}
                onClick={() => pedir({ tipo: "incluirFormatoDeFolha", formato: escolhido }, "Medindo o carimbo")}>
                + Incluir folha
              </Botao>
            </>
          ) : (
            <span className={styles.apagado}>
              {folhas.carimbos.length === 0 ? "O projeto não tem nenhum carimbo carregado." : "Todos os carimbos do projeto já estão incluídos."}
            </span>
          )}
        </div>
      </Grupo>

      <Grupo titulo="Medidas e título"
        descricao="Em cm de papel, a partir da borda do carimbo; valem para todos os formatos. Os espaços contam só a crop: com 0, uma crop encosta na outra. O título e os níveis/anotações que passam da crop não entram na conta.">
        {margens.map(campo)}
        <Campo rotulo="Alinhar pelo nível" ajuda="Na linha, as elevações ficam com os níveis na mesma altura, como o Revit faz ao arrastar uma ao lado da outra. Desligado, alinham pela base da crop."
          alterado={configuracao.alinharPeloNivel !== folhas.configuracao.alinharPeloNivel}>
          <Interruptor ligado={configuracao.alinharPeloNivel} rotuloAcessivel="Alinhar pelo nível"
            aoMudar={(alinharPeloNivel) => setEditada({ ...configuracao, alinharPeloNivel })} />
        </Campo>
        {carimbo.map(campo)}
        <Campo rotulo="Quantitativo na última folha" ajuda="Deixa livre, na última folha, uma faixa da borda direita para a esquerda (altura toda) para o quantitativo."
          alterado={configuracao.quantitativo !== folhas.configuracao.quantitativo}>
          <Interruptor ligado={configuracao.quantitativo} rotuloAcessivel="Quantitativo na última folha"
            aoMudar={(quantitativo) => setEditada({ ...configuracao, quantitativo })} />
        </Campo>
        {configuracao.quantitativo && campo({ chave: "quantitativoLarguraCm", rotulo: "Largura do quantitativo", ajuda: "Da borda direita da última folha para a esquerda." })}
        <Campo rotulo="Tipo de título" idDoControle={idDoTitulo} ajuda="O tipo de vista na folha das elevações (define o título)."
          alterado={configuracao.tipoDoTitulo !== folhas.configuracao.tipoDoTitulo}
          erro={tituloSumiu ? "Esse tipo não existe mais no projeto." : undefined}>
          <Selecao id={idDoTitulo} invalida={tituloSumiu}
            opcoes={[
              { valor: 0, rotulo: "O que as vistas já têm" },
              ...(tituloSumiu ? [{ valor: configuracao.tipoDoTitulo ?? 0, rotulo: "(apagado do projeto)" }] : []),
              ...folhas.titulos.map((tipo) => ({ valor: tipo.id, rotulo: tipo.nome })),
            ]}
            valor={configuracao.tipoDoTitulo ?? 0}
            aoMudar={(tipo) => setEditada({ ...configuracao, tipoDoTitulo: tipo || null })} />
        </Campo>
        {posicoes.map(posicao)}
        <div className={styles.barra}>
          <Botao variante="primario" disabled={travado || !alterada || !todasValidas}
            onClick={() => {
              pedir({ tipo: "salvarConfiguracaoDasFolhas", configuracao }, "Salvando as medidas das folhas");
              setEditada(null);
            }}>
            Salvar medidas
          </Botao>
          {alterada && <Botao variante="texto" onClick={() => setEditada(null)}>Descartar alterações</Botao>}
        </div>
      </Grupo>

      <Grupo titulo={`Folhas com elevações (${folhas.detectadas.length})`}
        descricao="Lidas do modelo: toda folha que tem elevação de conjunto. Outras vistas nelas (detalhes, legendas, tabelas) travam o Organizar, que refaz essas folhas.">
        {folhas.detectadas.length === 0 ? (
          <p className={styles.apagado}>Nenhuma folha tem elevação de conjunto ainda.</p>
        ) : (
          <Tabela>
            <thead>
              <tr>
                <TituloDeColuna>Folha</TituloDeColuna>
                <TituloDeColuna>Elevações</TituloDeColuna>
                <TituloDeColuna ajuda="Vistas e tabelas que não são elevação de conjunto">Outras</TituloDeColuna>
              </tr>
            </thead>
            <tbody>
              {folhas.detectadas.map((folha) => (
                <tr key={folha.id}>
                  <Celula>
                    {folha.rotulo}
                    {folha.id === folhas.inicial && <> <span className={`${styles.situacao} ${styles.ok}`}>inicial</span></>}
                  </Celula>
                  <Celula>{folha.elevacoes.join(", ")}</Celula>
                  <Celula>
                    {folha.outras.length > 0
                      ? <span className={`${styles.situacao} ${styles.erro}`} title="Tire desta folha para poder organizar">{folha.outras.join(", ")}</span>
                      : <span className={styles.apagado}>—</span>}
                  </Celula>
                </tr>
              ))}
            </tbody>
          </Tabela>
        )}
        {folhas.foraDeFolha.length > 0 && (
          <NotaDeRodape>Fora de folha: {folhas.foraDeFolha.join(", ")}. O Organizar põe todas.</NotaDeRodape>
        )}
      </Grupo>

      <Grupo titulo="Organizar"
        descricao="Refaz as folhas com elevações a partir da inicial: as elevações dos conjuntos entram na ordem da numeração, em linhas de cima para baixo, sem entrar no quadro do carimbo. Em cada linha entra a próxima que cabe; as que não couberam começam a linha seguinte. Faltando folha, cria; sobrando vazia, apaga. Elevações de detalhe nunca entram. Antes de mudar qualquer coisa, mostra a prévia.">
        {folhas.bloqueio && <Aviso tom="atencao" titulo="Ainda não dá para organizar">{folhas.bloqueio}</Aviso>}
        {alterada && <Aviso tom="informacao">Salve as medidas antes: o Organizar usa as gravadas no projeto.</Aviso>}
        <div className={styles.barra}>
          <Botao variante={folhas.detectadas.length > 0 ? "refazer" : "primario"} disabled={travado || folhas.bloqueio !== null || alterada}
            title={folhas.bloqueio ?? "Mostra a prévia e pede confirmação"}
            onClick={() => pedir({ tipo: "organizarFolhas" }, "Montando a prévia das folhas")}>
            {props.ocupado === "Montando a prévia das folhas" ? "Medindo as vistas…" : "Organizar folhas"}
          </Botao>
          <span className={styles.apagado}>
            {totalNasFolhas} elevação(ões) em {folhas.detectadas.length} folha(s)
            {folhas.foraDeFolha.length > 0 && ` · ${folhas.foraDeFolha.length} fora de folha`}
          </span>
        </div>
      </Grupo>
    </>
  );
}
