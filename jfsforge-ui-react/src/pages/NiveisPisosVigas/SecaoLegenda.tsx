import { Campo, EntradaDeTexto, Grupo, Segmentado, Selecao } from "../../ui";
import { AvisoDaLegenda } from "./AvisoDaLegenda";
import styles from "./NiveisPisosVigas.module.css";
import type { ConfiguracaoDaLegenda, FormaDaLegenda, ItemDoProjeto, Nivel, SituacaoDaLegenda } from "./tipos";

const formas: { valor: FormaDaLegenda; rotulo: string }[] = [
  { valor: "retangulo", rotulo: "Retângulos" },
  { valor: "circulo", rotulo: "Círculos" },
];

/** Tipo de texto: 0 = padrão do projeto. */
const PADRAO_DO_PROJETO = 0;

type Props = {
  legenda: ConfiguracaoDaLegenda;
  situacao: SituacaoDaLegenda;
  /** reler = o nome mudou e o Revit precisa procurar a legenda de novo. */
  aoMudar: (parcial: Partial<ConfiguracaoDaLegenda>, reler?: boolean) => void;
  tiposDeTexto: ItemDoProjeto[];
  linhasDaBorda: ItemDoProjeto[];
  /** Linhas médias: o contorno quando nada foi escolhido. */
  linhaPadrao: number | null;
  niveis: Nivel[];
};

/** Seção "Legenda": a vista (criada pelo usuário), título, forma das cores, contorno e textos, com uma prévia. */
export function SecaoLegenda({ legenda, situacao, aoMudar, tiposDeTexto, linhasDaBorda, linhaPadrao, niveis }: Props) {
  // Sem escolha (ou estilo que sumiu do projeto) = linhas médias; sem elas, o primeiro.
  const valorDaLinha = legenda.linhaDaBorda != null && linhasDaBorda.some((linha) => linha.id === legenda.linhaDaBorda)
    ? legenda.linhaDaBorda
    : linhaPadrao ?? linhasDaBorda[0]?.id ?? 0;
  const contornoVisivel = !/invis/i.test(linhasDaBorda.find((linha) => linha.id === valorDaLinha)?.nome ?? "invis");
  const opcoesDeTexto = [{ valor: PADRAO_DO_PROJETO, rotulo: "Padrão do projeto" }, ...tiposDeTexto.map((tipo) => ({ valor: tipo.id, rotulo: tipo.nome }))];
  const valorDoTexto = (id: number | null) => (id != null && tiposDeTexto.some((tipo) => tipo.id === id) ? id : PADRAO_DO_PROJETO);
  const titulo = legenda.titulo.trim();

  return (
    <>
      <AvisoDaLegenda situacao={situacao} />

      <Grupo
        titulo="Vista da legenda"
        descricao="Crie no projeto uma legenda com este nome (Vista › Legendas › Legenda; pode estar nas folhas). A cada rodada o que a ferramenta desenhou nela é refeito, e o que você desenhou à mão fica. A ferramenta não cria vistas."
      >
        <Campo
          rotulo="Nome da legenda"
          idDoControle="nomeDaLegenda"
          ajuda={situacao.existe ? `Achada no projeto: "${situacao.nome}".` : undefined}
          erro={legenda.nome.trim() ? undefined : "Dê um nome à legenda"}
        >
          <EntradaDeTexto id="nomeDaLegenda" valor={legenda.nome} aoMudar={(nome) => aoMudar({ nome }, true)} invalida={!legenda.nome.trim()} />
        </Campo>
      </Grupo>

      <Grupo titulo="Desenho">
        <Campo rotulo="Título" ajuda="Vazio = sem título." idDoControle="tituloDaLegenda">
          <EntradaDeTexto id="tituloDaLegenda" valor={legenda.titulo} aoMudar={(novo) => aoMudar({ titulo: novo })} />
        </Campo>
        <Campo rotulo="Cores como">
          <Segmentado opcoes={formas} valor={legenda.forma} aoMudar={(forma) => aoMudar({ forma })} rotuloAcessivel="Forma das cores" />
        </Campo>
        <Campo rotulo="Linha do contorno" ajuda="Em volta de cada forma. A forma vazia dos níveis sem cor sempre tem contorno (linhas médias, se aqui estiver invisível).">
          {linhasDaBorda.length > 0 ? (
            <Selecao
              opcoes={linhasDaBorda.map((linha) => ({ valor: linha.id, rotulo: linha.nome }))}
              valor={valorDaLinha}
              aoMudar={(id) => aoMudar({ linhaDaBorda: id === linhaPadrao ? null : id })}
              rotuloAcessivel="Estilo de linha do contorno"
            />
          ) : (
            <span className={styles.vazio}>Padrão do Revit</span>
          )}
        </Campo>
        <Campo rotulo="Texto do título">
          <Selecao
            opcoes={opcoesDeTexto}
            valor={valorDoTexto(legenda.tipoDeTextoDoTitulo)}
            aoMudar={(id) => aoMudar({ tipoDeTextoDoTitulo: id === PADRAO_DO_PROJETO ? null : id })}
            rotuloAcessivel="Tipo de texto do título"
          />
        </Campo>
        <Campo rotulo="Texto dos níveis" ajuda="O tamanho das formas acompanha a altura deste texto.">
          <Selecao
            opcoes={opcoesDeTexto}
            valor={valorDoTexto(legenda.tipoDeTextoDosNiveis)}
            aoMudar={(id) => aoMudar({ tipoDeTextoDosNiveis: id === PADRAO_DO_PROJETO ? null : id })}
            rotuloAcessivel="Tipo de texto dos níveis"
          />
        </Campo>
      </Grupo>

      <Grupo titulo="Prévia" descricao="Aproximada: no Revit valem as fontes dos tipos de texto.">
        <div className={styles.previa}>
          {titulo && <div className={styles.previaTitulo}>{titulo}</div>}
          {niveis.length === 0 ? (
            <p className={styles.vazio}>Sem níveis para mostrar.</p>
          ) : niveis.map((nivel) => (
            <div key={nivel.cotaMm} className={styles.previaLinha}>
              <span
                className={legenda.forma === "circulo" ? styles.previaCirculo : styles.previaRetangulo}
                style={{
                  background: nivel.cor ?? "transparent",
                  // Sem cor: só o contorno, sempre visível.
                  border: nivel.cor === null || contornoVisivel ? "1px solid #000" : "none",
                }}
              />
              <span>{nivel.rotulo}</span>
            </div>
          ))}
        </div>
      </Grupo>
    </>
  );
}
