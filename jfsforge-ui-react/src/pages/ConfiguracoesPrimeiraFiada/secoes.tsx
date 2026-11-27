import { useState, type ReactNode } from "react";
import { formatar, iguais, obter } from "./caminhos";
import { useJanela } from "./contexto";
import { Aviso, Campo, CampoEscolha, CampoNumerico, EntradaNumerica, Interruptor, SeletorDeLinha, VoltarAFabrica } from "./controles";
import type { CustoDaPeca, DescricaoDeRegra } from "./tipos";
import styles from "./ConfiguracoesPrimeiraFiada.module.css";

function CabecalhoDaSecao(props: { titulo: string; descricao: string }) {
  return (
    <header className={styles.cabecalhoDaSecao}>
      <h2 className={styles.tituloDaSecao}>{props.titulo}</h2>
      <p className={styles.descricaoDaSecao}>{props.descricao}</p>
    </header>
  );
}

function Grupo(props: { titulo?: string; children: ReactNode }) {
  return (
    <section className={styles.grupo}>
      {props.titulo && <h3 className={styles.tituloDoGrupo}>{props.titulo}</h3>}
      <div className={styles.grupoCorpo}>{props.children}</div>
    </section>
  );
}

// ─── Geral ──────────────────────────────────────────────────────────────────────

export function SecaoEncontros() {
  return (
    <>
      <CabecalhoDaSecao titulo="Encontros" descricao="Quem passa na 1ª fiada quando nenhuma das paredes do encontro tem blocos. A 2ª fiada é sempre o inverso." />
      <Aviso tom="informacao" titulo="T e cruz são decididos pelo encaixe">
        A parede que passa leva o 54 centrado; o plugin testa as combinações e fica com a que fecha melhor a modulação.
      </Aviso>
      <Grupo>
        <CampoEscolha
          caminho={["QuemPassa", "CantoL"]}
          rotulo="Canto em L"
          ajuda="Qual parede atravessa o canto na 1ª fiada."
          opcoes={[
            { valor: "Horizontal", rotulo: "Horizontal" },
            { valor: "Vertical", rotulo: "Vertical" },
            { valor: "MaisLonga", rotulo: "A mais longa" },
            { valor: "MaisCurta", rotulo: "A mais curta" },
          ]}
        />
        <CampoEscolha
          caminho={["QuemPassa", "Obliquo"]}
          rotulo="Encontro oblíquo"
          ajuda="Encontros fora de 90° não são amarrados; a regra só escolhe quem segue até a face."
          opcoes={[
            { valor: "MaisProximaDaHorizontal", rotulo: "Mais perto da horizontal" },
            { valor: "MaisLonga", rotulo: "A mais longa" },
          ]}
        />
        <CampoEscolha
          caminho={["QuemPassa", "Desempate"]}
          rotulo="Desempate"
          ajuda="Quando a regra não decide (paredes iguais ou a 45°)."
          opcoes={[
            { valor: "MaisAntiga", rotulo: "A mais antiga", detalhe: "A parede criada antes no Revit passa." },
            { valor: "MaisNova", rotulo: "A mais nova", detalhe: "A parede criada depois no Revit passa." },
          ]}
        />
      </Grupo>
    </>
  );
}

export function SecaoForaDoModulo() {
  const { configuracao } = useJanela();
  const comportamento = configuracao.ForaDoModulo.Comportamento;

  return (
    <>
      <CabecalhoDaSecao titulo="Fora do módulo" descricao="O que fazer quando a medida de um trecho não fecha com as peças (medidas de eixo a eixo que não são múltiplas de 5 cm)." />
      <Grupo>
        <CampoEscolha
          caminho={["ForaDoModulo", "Comportamento"]}
          rotulo="Comportamento"
          opcoes={[
            { valor: "DistribuirNasJuntas", rotulo: "Juntas variáveis", recomendada: true, detalhe: "Nunca deixa trecho sem bloco: a diferença vai para as juntas e a parede fica vermelha." },
            { valor: "FolgaNaPontaLivre", rotulo: "Folga na ponta livre", detalhe: "Deixa uma sobra no fim da parede (só em ponta livre)." },
            { valor: "NaoLancar", rotulo: "Não lançar", detalhe: "O trecho fica sem blocos, com aviso." },
          ]}
        />
      </Grupo>

      {comportamento === "DistribuirNasJuntas" && (
        <Grupo titulo="Espessura das juntas">
          <CampoNumerico caminho={["ForaDoModulo", "JuntaMinimaIdealCm"]} rotulo="Mínima ideal" />
          <CampoNumerico caminho={["ForaDoModulo", "JuntaMaximaIdealCm"]} rotulo="Máxima ideal" />
          <CampoNumerico caminho={["ForaDoModulo", "JuntaMinimaAceitaCm"]} rotulo="Mínima aceita" ajuda="Abaixo disso o trecho não é lançado. Entre a aceita e a ideal, só em último caso." />
          <CampoNumerico caminho={["ForaDoModulo", "JuntaMaximaAceitaCm"]} rotulo="Máxima aceita" ajuda="Acima disso o trecho não é lançado. Entre a ideal e a aceita, só em último caso." />
        </Grupo>
      )}

      {comportamento === "FolgaNaPontaLivre" && (
        <Grupo>
          <CampoNumerico caminho={["ForaDoModulo", "FolgaMaximaCm"]} rotulo="Folga máxima" />
        </Grupo>
      )}
    </>
  );
}

export function SecaoOtimizacao() {
  const { configuracao } = useJanela();
  return (
    <>
      <CabecalhoDaSecao titulo="Otimização do L" descricao="Nos cantos em L sem blocos, o plugin pode desviar da regra de quem passa quando isso melhora bem a modulação." />
      <Grupo>
        <CampoEscolha
          caminho={["Otimizacao", "Modo"]}
          rotulo="Modo"
          opcoes={[
            { valor: "ComLimiar", rotulo: "Com limiar", recomendada: true, detalhe: "Segue a regra e só desvia se o ganho passar do limiar." },
            { valor: "Livre", rotulo: "Livre", detalhe: "Fica sempre com a combinação de menor custo." },
            { valor: "SoRegra", rotulo: "Só a regra", detalhe: "Nunca desvia." },
          ]}
        />
        {configuracao.Otimizacao.Modo === "ComLimiar" && (
          <CampoNumerico caminho={["Otimizacao", "Limiar"]} rotulo="Limiar" ajuda="Ganho mínimo, em pontos, para desviar num canto. Calibrado: 100 (ganhos pequenos ficam abaixo de 90, os que valem a pena acima de 160)." />
        )}
      </Grupo>
    </>
  );
}

export function SecaoFiada() {
  return (
    <>
      <CabecalhoDaSecao titulo="Fiada" descricao="Medidas verticais usadas pelos comandos de fiada." />
      <Grupo>
        <CampoNumerico caminho={["AlturaDaFiadaCm"]} rotulo="Altura da fiada" ajuda="Bloco + junta horizontal. A 2ª fiada é lançada esta altura acima da base da parede." />
      </Grupo>
    </>
  );
}

// ─── Projeto ────────────────────────────────────────────────────────────────────

export function SecaoCatalogo() {
  const { configuracao, alterar } = useJanela();
  const linhas = Object.keys(configuracao.Catalogo.Tipos);
  const [linha, setLinha] = useState(linhas[0]);
  const tipos = configuracao.Catalogo.Tipos[linha] ?? {};

  return (
    <>
      <CabecalhoDaSecao titulo="Catálogo de tipos" descricao="Nome do tipo de família de bloco usado para cada peça. Tipo que não existir no projeto gera aviso e a peça não é lançada." />
      <SeletorDeLinha linhas={linhas} atual={linha} aoEscolher={setLinha} />
      <Grupo>
        {Object.keys(tipos).sort((a, b) => Number(b) - Number(a)).map((comprimento) => (
          <Campo key={comprimento} rotulo={`Peça de ${comprimento} cm`} caminho={["Catalogo", "Tipos", linha, comprimento]}>
            <span className={styles.entrada}>
              <input
                aria-label={`Tipo da peça de ${comprimento} cm`}
                value={tipos[comprimento]}
                onChange={(evento) => alterar(["Catalogo", "Tipos", linha, comprimento], evento.target.value)}
                spellCheck={false}
              />
            </span>
          </Campo>
        ))}
      </Grupo>
    </>
  );
}

// ─── Avançado ───────────────────────────────────────────────────────────────────

const AVISO_AVANCADO = "Estes valores mudam a modulação. Foram calibrados em plantas de referência; se algo sair estranho, use “Voltar à fábrica” no campo ou “Restaurar fábrica”.";

export function SecaoRegras() {
  const { configuracao, fabrica, regras, alterar } = useJanela();
  const grupos: { tipo: DescricaoDeRegra["Tipo"]; titulo: string; descricao: string }[] = [
    { tipo: "Restricao", titulo: "Restrições", descricao: "Eliminam a solução que as viola." },
    { tipo: "Preferencia", titulo: "Preferências", descricao: "Somam custo; vence a solução mais barata. Os valores ficam na tabela de peças e nos pesos." },
    { tipo: "Amarracao", titulo: "Amarração entre fiadas", descricao: "Custo das juntas da 2ª fiada sobre as da 1ª." },
  ];

  const ajuste = (id: string) => configuracao.Regras[id] ?? { Ligada: true, Peso: 1 };

  return (
    <>
      <CabecalhoDaSecao titulo="Regras" descricao="Ligue ou desligue cada regra e ajuste o multiplicador do custo dela (1 = como calibrado)." />
      <Aviso tom="atencao" titulo="Avançado">{AVISO_AVANCADO}</Aviso>
      {grupos.map((grupo) => (
        <Grupo key={grupo.tipo} titulo={grupo.titulo}>
          <p className={styles.grupoDescricao}>{grupo.descricao}</p>
          {regras.filter((regra) => regra.Tipo === grupo.tipo).map((regra) => {
            const atual = ajuste(regra.Id);
            const alterada = !iguais(atual, fabrica.Regras[regra.Id] ?? { Ligada: true, Peso: 1 });
            return (
              <div key={regra.Id} className={`${styles.regra} ${atual.Ligada ? "" : styles.regraDesligada}`}>
                <div className={styles.campoTexto}>
                  <span className={styles.campoRotulo}>
                    {regra.Nome}
                    {alterada && <span className={styles.marcaAlterado} title="Diferente do padrão de fábrica" />}
                  </span>
                  <p className={styles.campoAjuda}>{regra.Descricao}</p>
                </div>
                <div className={styles.regraControles}>
                  {grupo.tipo !== "Restricao" && (
                    <span title="Multiplicador do custo da regra">
                      <EntradaNumericaDaRegra id={regra.Id} />
                    </span>
                  )}
                  <button
                    type="button"
                    role="switch"
                    aria-checked={atual.Ligada}
                    aria-label={`Ligar ou desligar ${regra.Nome}`}
                    className={`${styles.interruptor} ${atual.Ligada ? styles.interruptorLigado : ""}`}
                    onClick={() => alterar(["Regras", regra.Id], { ...atual, Ligada: !atual.Ligada })}
                  >
                    <span className={styles.interruptorBolinha} />
                  </button>
                </div>
              </div>
            );
          })}
        </Grupo>
      ))}
    </>
  );
}

/** Multiplicador da regra: a entrada só existe na configuração depois que a regra é ajustada uma vez. */
function EntradaNumericaDaRegra({ id }: { id: string }) {
  const { configuracao, alterar } = useJanela();
  if (!configuracao.Regras[id]) {
    return (
      <button type="button" className={styles.botaoMultiplicador} onClick={() => alterar(["Regras", id], { Ligada: true, Peso: 1 })} title="Ajustar o multiplicador">
        × 1
      </button>
    );
  }
  return <EntradaNumerica caminho={["Regras", id, "Peso"]} unidade="×" compacta rotuloAcessivel="Multiplicador" />;
}

const COLUNAS_NUMERICAS: { chave: keyof CustoDaPeca; titulo: string; ajuda: string; podeProibir?: boolean; inteiro?: boolean }[] = [
  { chave: "NoTrecho", titulo: "No trecho", ajuda: "Custo em posição comum do trecho. 0 = peça desejada." },
  { chave: "NaQuina", titulo: "Na quina", ajuda: "Custo como peça da quina do L (a que atravessa a outra parede).", podeProibir: true },
  { chave: "NaPontaLivre", titulo: "Ponta livre", ajuda: "Custo no fim de parede sem encontro.", podeProibir: true },
  { chave: "ForaDoMeioDaParede", titulo: "Fora do meio", ajuda: "Custo extra fora do meio do trecho (empurra para o meio)." },
  { chave: "AoLadoDo54", titulo: "Ao lado do 54", ajuda: "Custo extra por 54 encostado em linha." },
  { chave: "EncostadaNaQuina", titulo: "Na quina do L", ajuda: "Custo extra encostada numa quina de L." },
  { chave: "MaximoPorTrecho", titulo: "Máx./trecho", ajuda: "Quantas dessas peças cabem num trecho.", inteiro: true },
];

const COLUNAS_SIM_NAO: { chave: keyof CustoDaPeca; titulo: string; ajuda: string }[] = [
  { chave: "PodeEncostarNo54Perpendicular", titulo: "Encosta no 54 ⟂", ajuda: "Pode ficar na ponta que para encostada, perpendicular, no 54 do T/cruz." },
  { chave: "PodeFicarNaAmarracaoDoL", titulo: "Amarração do L", ajuda: "Pode ficar na ponta que para num L sem pagar “fora do meio”." },
  { chave: "AvisarNoTrecho", titulo: "Avisar", ajuda: "Avisa o usuário quando usada fora da ponta livre." },
];

export function SecaoTabelaDePecas() {
  const { configuracao, fabrica, alterar } = useJanela();
  const linhas = Object.keys(configuracao.Linhas);
  const [linha, setLinha] = useState(linhas[0]);
  const pecas = configuracao.Linhas[linha]?.Pecas ?? {};
  const comprimentos = Object.keys(pecas).sort((a, b) => Number(b) - Number(a));

  return (
    <>
      <CabecalhoDaSecao titulo="Tabela de peças" descricao="Quanto custa cada peça em cada lugar e os cuidados de cada uma. É a escala que decide quais peças entram." />
      <Aviso tom="atencao" titulo="Avançado">
        {AVISO_AVANCADO} Escala: 0 desejado · 10–30 aceitável · 50–100 evitar · 200–300 quase nunca.
      </Aviso>
      <SeletorDeLinha linhas={linhas} atual={linha} aoEscolher={setLinha} />

      <h3 className={styles.tituloDeTabela}>Custos</h3>
      <div className={styles.tabelaRolagem}>
        <table className={styles.tabela}>
          <thead>
            <tr>
              <th scope="col">Peça</th>
              {COLUNAS_NUMERICAS.filter((coluna) => !coluna.inteiro).map((coluna) => <th key={coluna.chave} scope="col" title={coluna.ajuda}>{coluna.titulo}</th>)}
              <th scope="col" aria-label="Voltar à fábrica" />
            </tr>
          </thead>
          <tbody>
            {comprimentos.map((comprimento) => {
              const peca = pecas[comprimento];
              const base = ["Linhas", linha, "Pecas", comprimento];
              return (
                <tr key={comprimento}>
                  <th scope="row" className={styles.celulaPeca}>{comprimento}</th>
                  {COLUNAS_NUMERICAS.filter((coluna) => !coluna.inteiro).map((coluna) => {
                    const valor = peca[coluna.chave] as number | null;
                    const valorDeFabrica = obter(fabrica, [...base, coluna.chave]) as number | null;
                    return (
                      <td key={coluna.chave}>
                        {coluna.podeProibir && valor === null ? (
                          <button
                            type="button"
                            className={`${styles.proibida} ${valorDeFabrica !== null ? styles.entradaAlterada : ""}`}
                            title="Proibida aqui. Clique para permitir."
                            onClick={() => alterar([...base, coluna.chave], valorDeFabrica ?? 0)}
                          >
                            proibida
                          </button>
                        ) : (
                          <span className={styles.celulaComProibir}>
                            <EntradaNumerica caminho={[...base, coluna.chave]} compacta rotuloAcessivel={`${coluna.titulo}, peça ${comprimento}`} />
                            {coluna.podeProibir && (
                              <button type="button" className={styles.botaoProibir} title="Proibir esta peça aqui" aria-label={`Proibir a peça ${comprimento}: ${coluna.titulo}`} onClick={() => alterar([...base, coluna.chave], null)}>
                                ⊘
                              </button>
                            )}
                          </span>
                        )}
                      </td>
                    );
                  })}
                  <td><VoltarAFabrica caminho={base} /></td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      <h3 className={styles.tituloDeTabela}>Cuidados e limites</h3>
      <div className={styles.tabelaRolagem}>
        <table className={styles.tabela}>
          <thead>
            <tr>
              <th scope="col">Peça</th>
              {COLUNAS_SIM_NAO.map((coluna) => <th key={coluna.chave} scope="col" title={coluna.ajuda} className={styles.celulaCentro}>{coluna.titulo}</th>)}
              {COLUNAS_NUMERICAS.filter((coluna) => coluna.inteiro).map((coluna) => <th key={coluna.chave} scope="col" title={coluna.ajuda}>{coluna.titulo}</th>)}
            </tr>
          </thead>
          <tbody>
            {comprimentos.map((comprimento) => {
              const base = ["Linhas", linha, "Pecas", comprimento];
              return (
                <tr key={comprimento}>
                  <th scope="row" className={styles.celulaPeca}>{comprimento}</th>
                  {COLUNAS_SIM_NAO.map((coluna) => (
                    <td key={coluna.chave} className={styles.celulaCentro}>
                      <Interruptor caminho={[...base, coluna.chave]} rotuloAcessivel={`${coluna.titulo}, peça ${comprimento}`} />
                    </td>
                  ))}
                  {COLUNAS_NUMERICAS.filter((coluna) => coluna.inteiro).map((coluna) => (
                    <td key={coluna.chave}>
                      <EntradaNumerica caminho={[...base, coluna.chave]} compacta inteiro rotuloAcessivel={`${coluna.titulo}, peça ${comprimento}`} />
                    </td>
                  ))}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      <p className={styles.notaDeRodape}>Passe o mouse sobre o título de cada coluna para ver o que ela significa. Células com fundo destacado diferem da fábrica.</p>
    </>
  );
}

export function SecaoPesos() {
  const { configuracao } = useJanela();
  const linhas = Object.keys(configuracao.Linhas);
  const [linha, setLinha] = useState(linhas[0]);
  const base = ["Linhas", linha, "Pesos"];

  return (
    <>
      <CabecalhoDaSecao titulo="Pesos" descricao="Custos que não dependem de uma peça: por peça usada, folga, juntas variáveis e amarração entre as fiadas." />
      <Aviso tom="atencao" titulo="Avançado">{AVISO_AVANCADO}</Aviso>
      <SeletorDeLinha linhas={linhas} atual={linha} aoEscolher={setLinha} />
      <Grupo titulo="Modulação do trecho">
        <CampoNumerico caminho={[...base, "PorPecaUsada"]} rotulo="Por peça usada" unidade="pts" ajuda="Desempata soluções de mesmo custo: menos peças, menos juntas." />
        <CampoNumerico caminho={[...base, "PorCentimetroDeFolga"]} rotulo="Por cm de folga" unidade="pts/cm" ajuda="Só na opção “folga na ponta livre”." />
      </Grupo>
      <Grupo titulo="Juntas variáveis (fora do módulo)">
        <CampoNumerico caminho={[...base, "PorCentimetroDeJuntaVariavel"]} rotulo="Por cm alterado" unidade="pts/cm" ajuda="Cada centímetro somado ou tirado das juntas." />
        <CampoNumerico caminho={[...base, "JuntaForaDaFaixaIdeal"]} rotulo="Junta fora da faixa ideal" unidade="pts" ajuda="Por junta fora da faixa ideal — só se não houver outro jeito." />
      </Grupo>
      <Grupo titulo="Amarração entre a 1ª e a 2ª fiada">
        <CampoNumerico caminho={[...base, "JuntaAPrumo"]} rotulo="Junta a prumo" unidade="pts" ajuda="Por junta de cima quase alinhada com uma de baixo." />
        <CampoNumerico caminho={[...base, "JuntaAPrumoAteCm"]} rotulo="A prumo até" unidade="cm" ajuda="Distância entre juntas abaixo da qual é junta a prumo." />
        <CampoNumerico caminho={[...base, "AmarracaoFraca"]} rotulo="Amarração fraca" unidade="pts" ajuda="Por junta pouco afastada da de baixo." />
        <CampoNumerico caminho={[...base, "AmarracaoFracaAteCm"]} rotulo="Fraca até" unidade="cm" ajuda="Distância abaixo da qual a amarração é fraca." />
        <CampoNumerico caminho={[...base, "AmarracaoMenorQueMeioBloco"]} rotulo="Menor que meio bloco" unidade="pts" ajuda="Por junta entre a amarração fraca e meio módulo." />
      </Grupo>
    </>
  );
}

export function SecaoLimites() {
  const { configuracao } = useJanela();
  const linhas = Object.keys(configuracao.Linhas);
  const [linha, setLinha] = useState(linhas[0]);
  const base = ["Linhas", linha, "Limites"];

  return (
    <>
      <CabecalhoDaSecao titulo="Limites do gerador" descricao="Quantas combinações de peças o plugin testa em cada trecho." />
      <Aviso tom="atencao" titulo="Avançado">
        Limite baixo demais pode deixar de fora a única solução de um trecho; alto demais deixa o cálculo lento.
      </Aviso>
      <SeletorDeLinha linhas={linhas} atual={linha} aoEscolher={setLinha} />
      <Grupo>
        <CampoNumerico caminho={[...base, "EspeciaisPorTrecho"]} rotulo="Peças especiais por trecho" unidade="" inteiro ajuda="Sem contar as peças que fazem a quina. De 1 a 6." />
        <CampoNumerico caminho={[...base, "EspeciaisNoMeio"]} rotulo="Peças especiais no meio" unidade="" inteiro ajuda="Centradas no trecho, com um inteiro entre elas. De 0 a 3." />
      </Grupo>
    </>
  );
}

export function SecaoTolerancias() {
  return (
    <>
      <CabecalhoDaSecao titulo="Tolerâncias" descricao="Precisão com que o plugin lê o desenho. Aumente só se o desenho tiver imprecisões e o plugin reclamar." />
      <Aviso tom="atencao" titulo="Avançado">{AVISO_AVANCADO}</Aviso>
      <Grupo>
        <CampoNumerico caminho={["Tolerancias", "ParalelismoGraus"]} rotulo="Paralelismo" />
        <CampoNumerico caminho={["Tolerancias", "AgrupamentoDeNosCm"]} rotulo="Agrupamento de encontros" />
        <CampoNumerico caminho={["Tolerancias", "PontaQuaseEncostadaCm"]} rotulo="Ponta quase encostada" />
        <CampoNumerico caminho={["Tolerancias", "MargemDeVizinhasCm"]} rotulo="Margem das vizinhas" />
        <CampoNumerico caminho={["Tolerancias", "EspessuraDoNucleoCm"]} rotulo="Espessura do núcleo" />
        <CampoNumerico caminho={["Tolerancias", "FechamentoCm"]} rotulo="Fechamento" />
      </Grupo>
    </>
  );
}

/** Resumo de um valor de fábrica para mensagens. */
export function descreverValor(valor: unknown): string {
  return typeof valor === "number" ? formatar(valor) : String(valor);
}
