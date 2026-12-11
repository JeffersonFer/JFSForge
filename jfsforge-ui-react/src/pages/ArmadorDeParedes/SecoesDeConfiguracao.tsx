import { Aviso, Botao, CabecalhoDeSecao, Campo, EntradaDeTexto, EntradaNumerica, Grupo, Interruptor, Segmentado, Selecao } from "../../ui";
import { bitolasEmUso, CAMPOS_DAS_EMENDAS, CAMPOS_DAS_REGRAS, regraValida, transpasseInvalido } from "./regras";
import { formatar } from "./textos";
import { CONFIGURACOES_DE_FABRICA, REGRAS_DE_FABRICA, transpasseDe, TRANSPASSE_PADRAO_CM, type Configuracoes, type IsolamentoDasCintas, type Regras } from "./tipos";
import styles from "./ArmadorDeParedes.module.css";

export function SecaoIdentificacao(props: {
  config: Configuracoes; tiposDeAco: string[]; tipoDoAcoExiste: boolean; comentarioInvalido: boolean;
  alterar: (patch: Partial<Configuracoes>) => void; restaurar: () => void;
}) {
  const { regras } = props.config;
  const atual = regras.nomeDoTipoDoAco;
  const opcoesDeAco = (escolhido: string) => [
    ...(props.tiposDeAco.includes(escolhido) ? [] : [{ valor: escolhido, rotulo: `${escolhido || "—"} (não existe no projeto)` }]),
    ...props.tiposDeAco.map((tipo) => ({ valor: tipo, rotulo: tipo })),
  ];
  const alterarRegras = (patch: Partial<Regras>) => props.alterar({ regras: { ...regras, ...patch } });
  const acoDoLintelExiste = props.tiposDeAco.includes(regras.nomeDoTipoDoAcoLintel);
  const semLintel = regras.modeloDoLintel.trim() === "";

  return (
    <>
      <CabecalhoDeSecao titulo="Identificação" descricao="Como a ferramenta reconhece as paredes e qual tipo de aço horizontal ela instancia." />
      <Aviso tom="atencao" titulo="Configuração avançada">Só mude se o template usar outros nomes. Valores errados impedem a ferramenta de achar as paredes ou o aço.</Aviso>
      <div className={styles.acoesDaSecao}>
        <Botao variante="texto" onClick={props.restaurar}>Restaurar padrões</Botao>
      </div>
      <Grupo>
        <Campo
          rotulo="Comentário de tipo das paredes"
          explicacao="Só paredes cujo tipo tem este Comentário de tipo podem ser selecionadas. A conta do perímetro (externas/internas) também usa só elas."
          alterado={props.config.comentarioParedes !== CONFIGURACOES_DE_FABRICA.comentarioParedes}
          erro={props.comentarioInvalido ? "Informe um comentário." : undefined}
        >
          <EntradaDeTexto valor={props.config.comentarioParedes} aoMudar={(comentarioParedes) => props.alterar({ comentarioParedes })} invalida={props.comentarioInvalido} rotuloAcessivel="Comentário de tipo das paredes" />
        </Campo>
        <Campo
          rotulo="Tipo do aço horizontal"
          explicacao="Tipo de Framing Estrutural instanciado como barra (cinta, verga e contraverga)."
          alterado={atual !== REGRAS_DE_FABRICA.nomeDoTipoDoAco}
          erro={props.tipoDoAcoExiste ? undefined : "Este tipo não existe no projeto: carregue a família ou escolha outro."}
        >
          <Selecao opcoes={opcoesDeAco(atual)} valor={atual} aoMudar={(nomeDoTipoDoAco) => alterarRegras({ nomeDoTipoDoAco })} invalida={!props.tipoDoAcoExiste} rotuloAcessivel="Tipo do aço horizontal" />
        </Campo>
      </Grupo>
      <Grupo titulo="Lintel">
        <Campo
          rotulo="Modelo das portas e janelas lintel"
          explicacao="Portas e janelas cujo tipo tem este Modelo (parâmetro de tipo) são lintéis: recebem o aço do lintel, mesmo com as vergas do caso desligadas. Vazio: nenhuma abertura é lintel."
          alterado={regras.modeloDoLintel !== REGRAS_DE_FABRICA.modeloDoLintel}
          dica={semLintel ? "Nenhuma abertura será tratada como lintel" : undefined}
        >
          <EntradaDeTexto valor={regras.modeloDoLintel} aoMudar={(modeloDoLintel) => alterarRegras({ modeloDoLintel })} rotuloAcessivel="Modelo das portas e janelas lintel" />
        </Campo>
        <Campo
          rotulo="Tipo do aço horizontal no lintel"
          explicacao="Tipo de Framing Estrutural instanciado nas barras dos lintéis."
          alterado={regras.nomeDoTipoDoAcoLintel !== REGRAS_DE_FABRICA.nomeDoTipoDoAcoLintel}
          dica={acoDoLintelExiste || semLintel ? undefined : "Não existe no projeto: os lintéis saem como verga comum, com o aço horizontal"}
        >
          <Selecao opcoes={opcoesDeAco(regras.nomeDoTipoDoAcoLintel)} valor={regras.nomeDoTipoDoAcoLintel} aoMudar={(nomeDoTipoDoAcoLintel) => alterarRegras({ nomeDoTipoDoAcoLintel })} rotuloAcessivel="Tipo do aço horizontal no lintel" />
        </Campo>
        <Campo
          rotulo="Armar o lintel como"
          explicacao={<>
            <p><strong>Só no vão</strong>: uma barra em cima da abertura, com o apoio de cada lado, como uma verga.</p>
            <p><strong>Cinta na parede</strong>: uma cinta na parede inteira, na cota dos blocos logo acima da abertura, toda com o aço do lintel e sempre com a dobra de 10 nas pontas (no encontro com outra parede não vira dobra de 35, mas o reto cresce o mesmo acréscimo de uma cinta comum). Se outra cinta do caso já cai nessa cota, ela passa a usar o aço do lintel nessa parede.</p>
          </>}
          alterado={regras.lintelComoCinta !== REGRAS_DE_FABRICA.lintelComoCinta}
        >
          <Segmentado
            opcoes={[{ valor: "vao", rotulo: "Só no vão" }, { valor: "cinta", rotulo: "Cinta na parede" }]}
            valor={regras.lintelComoCinta ? "cinta" : "vao"}
            aoMudar={(modo) => alterarRegras({ lintelComoCinta: modo === "cinta" })}
            rotuloAcessivel="Armar o lintel como"
          />
        </Campo>
        <Campo
          rotulo="Barra dupla no lintel"
          explicacao="Ligado: as barras dos lintéis saem com o parâmetro de instância “Barra Dupla” marcado. Desligado: desmarcado."
          alterado={regras.lintelComBarraDupla !== REGRAS_DE_FABRICA.lintelComBarraDupla}
        >
          <Interruptor ligado={regras.lintelComBarraDupla} aoMudar={(lintelComBarraDupla) => alterarRegras({ lintelComBarraDupla })} rotuloAcessivel="Barra dupla no lintel" />
        </Campo>
      </Grupo>
    </>
  );
}

export function SecaoRegras(props: { regras: Regras; alterar: (patch: Partial<Regras>) => void; restaurar: () => void }) {
  return (
    <>
      <CabecalhoDeSecao titulo="Regras" descricao="Medidas que o cálculo usa para cortar as cintas, apoiar as vergas e organizar o detalhamento. Valem para todos os casos." />
      <Aviso tom="atencao" titulo="Configuração avançada: não recomendado mexer">Estes valores mudam o aço criado. Altere só com necessidade; use “Restaurar padrões” para voltar.</Aviso>
      <div className={styles.acoesDaSecao}>
        <Botao variante="texto" onClick={props.restaurar}>Restaurar padrões</Botao>
      </div>
      <Grupo>
        {CAMPOS_DAS_REGRAS.map((campo) => <CampoDeRegra key={campo.chave} campo={campo} regras={props.regras} alterar={props.alterar} />)}
      </Grupo>
      <Grupo
        titulo="Barras longas (emendas)"
        descricao="Acima do comprimento máximo, o aço vira barras emendadas: a primeira com o máximo, as do meio com transpasse nas duas pontas e a última com o que sobra. As famílias encostam uma na outra; o transpasse é o parâmetro de cada barra."
      >
        {CAMPOS_DAS_EMENDAS.map((campo) => <CampoDeRegra key={campo.chave} campo={campo} regras={props.regras} alterar={props.alterar} />)}
        {bitolasEmUso(props.regras).map((tipo) => {
          const valor = transpasseDe(props.regras, tipo);
          const invalido = transpasseInvalido(props.regras, tipo);
          const rotulo = `Transpasse · ${tipo}`;
          return (
            <Campo
              key={tipo} rotulo={rotulo}
              explicacao={`Quanto cada barra avança depois da emenda (TRANSPASSE COMPA/COMPB): a sobreposição é o dobro, ${formatar(2 * valor)} cm.`}
              alterado={valor !== TRANSPASSE_PADRAO_CM}
              erro={invalido ? `Informe de 0 até ${formatar(Math.max(0, Math.floor((props.regras.comprimentoMaximoCm - 1) / 2)))} cm (menos da metade do máximo).` : undefined}
              dica={`Padrão: ${formatar(TRANSPASSE_PADRAO_CM)} cm`}
            >
              <EntradaNumerica
                valor={valor} unidade="cm" invalida={invalido} rotuloAcessivel={rotulo}
                aoMudar={(novo) => props.alterar({ transpassePorBitolaCm: { ...props.regras.transpassePorBitolaCm, [tipo]: novo } })}
              />
            </Campo>
          );
        })}
      </Grupo>
    </>
  );
}

function CampoDeRegra(props: { campo: (typeof CAMPOS_DAS_REGRAS)[number]; regras: Regras; alterar: (patch: Partial<Regras>) => void }) {
  const { campo } = props;
  const valor = props.regras[campo.chave];
  const valido = regraValida(valor, campo.minimo);
  return (
    <Campo
      rotulo={campo.rotulo} explicacao={campo.explicacao}
      alterado={valor !== REGRAS_DE_FABRICA[campo.chave]}
      erro={valido ? undefined : `Informe um valor a partir de ${campo.minimo} cm.`}
      dica={`Padrão: ${formatar(REGRAS_DE_FABRICA[campo.chave])} cm`}
    >
      <EntradaNumerica valor={valor} unidade="cm" invalida={!valido} aoMudar={(novo) => props.alterar({ [campo.chave]: novo })} rotuloAcessivel={campo.rotulo} />
    </Campo>
  );
}

export function SecaoSelecao(props: { config: Configuracoes; alterar: (patch: Partial<Configuracoes>) => void; restaurar: () => void }) {
  const { config } = props;
  return (
    <>
      <CabecalhoDeSecao titulo="Seleção no Revit" descricao="O que a janela mostra numa vista 3D própria quando você seleciona paredes ou blocos. Ao terminar, o Revit volta para a vista em que você estava." />
      <div className={styles.acoesDaSecao}>
        <Botao variante="texto" onClick={props.restaurar}>Restaurar padrões</Botao>
      </div>
      <Grupo>
        <Campo
          rotulo="Isolar as paredes ao alterá-las"
          explicacao="Ligado: abre a vista 3D do Armador só com as paredes do comentário de tipo, sem blocos, para escolher rápido. Desligado: seleciona na vista atual."
          alterado={config.isolarParedes !== CONFIGURACOES_DE_FABRICA.isolarParedes}
        >
          <Interruptor ligado={config.isolarParedes} aoMudar={(isolarParedes) => props.alterar({ isolarParedes })} rotuloAcessivel="Isolar as paredes ao alterá-las" />
        </Campo>
        <Campo
          rotulo="Ao selecionar as cintas, mostrar"
          explicacao={<>
            <p><strong>Uma parede</strong>: os blocos da parede mais longa do caso. Um bloco por altura basta, então uma parede costuma ser suficiente.</p>
            <p><strong>Todas as paredes do caso</strong>: os blocos de todas elas.</p>
            <p>Só os blocos aparecem: a parede os cobriria e atrapalharia o clique.</p>
          </>}
          alterado={config.isolamentoDasCintas !== CONFIGURACOES_DE_FABRICA.isolamentoDasCintas}
          dica={config.isolamentoDasCintas === "todasAsParedes" ? "Pode demorar em modelos grandes" : undefined}
        >
          <Segmentado
            opcoes={[{ valor: "umaParede", rotulo: "Uma parede" }, { valor: "todasAsParedes", rotulo: "Todas do caso" }, { valor: "nenhum", rotulo: "Não isolar" }]}
            valor={config.isolamentoDasCintas}
            aoMudar={(isolamentoDasCintas: IsolamentoDasCintas) => props.alterar({ isolamentoDasCintas })}
            rotuloAcessivel="O que mostrar ao selecionar as cintas"
          />
        </Campo>
      </Grupo>
      {config.isolamentoDasCintas === "todasAsParedes" && (
        <Aviso tom="atencao" titulo="Todas as paredes do caso pesam no modelo">
          Achar e mostrar os blocos de todas as paredes do caso leva mais tempo em casos grandes (centenas de paredes, milhares de blocos). Prefira “Uma parede”: um bloco por altura de cinta já basta.
        </Aviso>
      )}
    </>
  );
}
