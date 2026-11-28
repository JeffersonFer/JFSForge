import { BotaoIcone, CabecalhoDeSecao, Celula, NotaDeRodape, SoAoPassarOMouse, Tabela, TituloDeBloco, TituloDeColuna, TituloDeLinha } from "../../../ui";
import { obter } from "../caminhos";
import { EntradaLigada, InterruptorLigado, useLinhaDeBlocos, VoltarAFabrica } from "../camposLigados";
import { useJanela } from "../contexto";
import type { CustoDaPeca } from "../tipos";
import { AvisoAvancado } from "./comum";
import styles from "../ConfiguracoesPrimeiraFiada.module.css";

type Coluna = { chave: keyof CustoDaPeca; titulo: string; ajuda: string };

/** Custos (pontos). "podeProibir": aceita null = peça proibida naquele lugar. */
const COLUNAS_DE_CUSTO: (Coluna & { podeProibir?: boolean })[] = [
  { chave: "NoTrecho", titulo: "No trecho", ajuda: "Custo em posição comum do trecho. 0 = peça desejada." },
  { chave: "NaQuina", titulo: "Na quina", ajuda: "Custo como peça da quina do L (a que atravessa a outra parede).", podeProibir: true },
  { chave: "NaPontaLivre", titulo: "Ponta livre", ajuda: "Custo no fim de parede sem encontro.", podeProibir: true },
  { chave: "NoBatente", titulo: "Faceando batente", ajuda: "Custo inteira faceando o batente de porta ou janela, por fora (termina no batente; o bloco de dentro começa a 1 cm). Proibida = paga o peso “batente fora da regra”, com aviso.", podeProibir: true },
  { chave: "SobraNoBatente", titulo: "Sobra no batente", ajuda: "Custo como a peça que o compatibilizador deixa no batente ao recortar um bloco que atravessa (ele encosta a peça no batente e a diferença vai para a junta de fora). Proibida = esta peça não pode ser a sobra.", podeProibir: true },
  { chave: "NoVao", titulo: "No vão", ajuda: "Custo inteira dentro do vão (some no recorte), no lugar do custo no trecho. Menor, para puxar compensadores para lá, mas nunca zero." },
  { chave: "ForaDoMeioDaParede", titulo: "Fora do meio", ajuda: "Custo extra fora do meio do trecho (empurra para o meio)." },
  { chave: "AoLadoDo54", titulo: "Ao lado do 54", ajuda: "Custo extra por 54 encostado em linha." },
  { chave: "EncostadaNaQuina", titulo: "Na quina do L", ajuda: "Custo extra encostada numa quina de L." },
];

const COLUNAS_SIM_NAO: Coluna[] = [
  { chave: "PodeEncostarNo54Perpendicular", titulo: "Encosta no 54 ⟂", ajuda: "Pode ficar na ponta que para encostada, perpendicular, no 54 do T/cruz." },
  { chave: "PodeFicarNaAmarracaoDoL", titulo: "Amarração do L", ajuda: "Pode ficar na ponta que para num L sem pagar “fora do meio”." },
  { chave: "AvisarNoTrecho", titulo: "Avisar", ajuda: "Avisa o usuário quando usada fora da ponta livre." },
];

const COLUNAS_DE_LIMITE: Coluna[] = [
  { chave: "MaximoPorTrecho", titulo: "Máx./trecho", ajuda: "Quantas dessas peças cabem num trecho." },
];

export function SecaoTabelaDePecas() {
  const { configuracao } = useJanela();
  const [linha, abasDasLinhas] = useLinhaDeBlocos(Object.keys(configuracao.Linhas));
  const pecas = configuracao.Linhas[linha]?.Pecas ?? {};
  const comprimentos = Object.keys(pecas).sort((primeiro, segundo) => Number(segundo) - Number(primeiro));
  const caminhoDaPeca = (comprimento: string) => ["Linhas", linha, "Pecas", comprimento];

  return (
    <>
      <CabecalhoDeSecao titulo="Tabela de peças" descricao="Quanto custa cada peça em cada lugar e os cuidados de cada uma. É a escala que decide quais peças entram." />
      <AvisoAvancado complemento="Escala: 0 desejado · 10–30 aceitável · 50–100 evitar · 200–300 quase nunca." />
      {abasDasLinhas}

      <TituloDeBloco>Custos</TituloDeBloco>
      <Tabela>
        <thead>
          <tr>
            <TituloDeColuna>Peça</TituloDeColuna>
            {COLUNAS_DE_CUSTO.map((coluna) => <TituloDeColuna key={coluna.chave} ajuda={coluna.ajuda}>{coluna.titulo}</TituloDeColuna>)}
            <TituloDeColuna rotuloAcessivel="Voltar à fábrica" />
          </tr>
        </thead>
        <tbody>
          {comprimentos.map((comprimento) => (
            <tr key={comprimento}>
              <TituloDeLinha>{comprimento}</TituloDeLinha>
              {COLUNAS_DE_CUSTO.map((coluna) => (
                <Celula key={coluna.chave}>
                  <CelulaDeCusto caminho={[...caminhoDaPeca(comprimento), coluna.chave]} podeProibir={coluna.podeProibir} rotulo={`${coluna.titulo}, peça ${comprimento}`} />
                </Celula>
              ))}
              <Celula><VoltarAFabrica caminho={caminhoDaPeca(comprimento)} /></Celula>
            </tr>
          ))}
        </tbody>
      </Tabela>

      <TituloDeBloco>Cuidados e limites</TituloDeBloco>
      <Tabela>
        <thead>
          <tr>
            <TituloDeColuna>Peça</TituloDeColuna>
            {COLUNAS_SIM_NAO.map((coluna) => <TituloDeColuna key={coluna.chave} ajuda={coluna.ajuda} centro>{coluna.titulo}</TituloDeColuna>)}
            {COLUNAS_DE_LIMITE.map((coluna) => <TituloDeColuna key={coluna.chave} ajuda={coluna.ajuda}>{coluna.titulo}</TituloDeColuna>)}
          </tr>
        </thead>
        <tbody>
          {comprimentos.map((comprimento) => (
            <tr key={comprimento}>
              <TituloDeLinha>{comprimento}</TituloDeLinha>
              {COLUNAS_SIM_NAO.map((coluna) => (
                <Celula key={coluna.chave} centro>
                  <InterruptorLigado caminho={[...caminhoDaPeca(comprimento), coluna.chave]} rotuloAcessivel={`${coluna.titulo}, peça ${comprimento}`} />
                </Celula>
              ))}
              {COLUNAS_DE_LIMITE.map((coluna) => (
                <Celula key={coluna.chave}>
                  <EntradaLigada caminho={[...caminhoDaPeca(comprimento), coluna.chave]} compacta rotuloAcessivel={`${coluna.titulo}, peça ${comprimento}`} />
                </Celula>
              ))}
            </tr>
          ))}
        </tbody>
      </Tabela>
      <NotaDeRodape>Passe o mouse sobre o título de cada coluna para ver o que ela significa. Células com fundo destacado diferem da fábrica.</NotaDeRodape>
    </>
  );
}

/** Custo da peça num lugar; quando pode ser proibida, ganha o botão ⊘ (e "proibida" volta a permitir com o valor de fábrica). */
function CelulaDeCusto(props: { caminho: string[]; podeProibir?: boolean; rotulo: string }) {
  const { configuracao, fabrica, alterar } = useJanela();
  const valor = obter(configuracao, props.caminho) as number | null;
  const valorDeFabrica = obter(fabrica, props.caminho) as number | null;

  if (props.podeProibir && valor === null) {
    return (
      <button
        type="button"
        className={`${styles.proibida} ${valorDeFabrica !== null ? styles.proibidaAlterada : ""}`}
        title="Proibida aqui. Clique para permitir."
        onClick={() => alterar(props.caminho, valorDeFabrica ?? 0)}
      >
        proibida
      </button>
    );
  }

  return (
    <span className={styles.custoComProibir}>
      <EntradaLigada caminho={props.caminho} compacta rotuloAcessivel={props.rotulo} />
      {props.podeProibir && (
        <SoAoPassarOMouse>
          <BotaoIcone tom="perigo" pequeno rotulo={`Proibir aqui: ${props.rotulo}`} onClick={() => alterar(props.caminho, null)}>⊘</BotaoIcone>
        </SoAoPassarOMouse>
      )}
    </span>
  );
}
