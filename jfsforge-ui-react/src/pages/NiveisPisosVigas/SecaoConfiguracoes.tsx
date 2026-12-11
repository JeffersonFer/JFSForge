import { Aviso, Campo, EntradaDeTexto, Grupo, Interruptor, Segmentado, Selecao } from "../../ui";
import { referencias, tiposDeVista } from "./opcoes";
import type { Configuracao, ItemDoProjeto, VistasDosFiltros } from "./tipos";

const precisoes = [
  { valor: "1", rotulo: "1 mm" },
  { valor: "5", rotulo: "5 mm" },
  { valor: "10", rotulo: "1 cm", recomendada: true },
];

/** Opções do tipo de cota: 0 = padrão do projeto; nas vigas, -1 = o mesmo dos pisos. */
const PADRAO_DO_PROJETO = 0;
const MESMO_DOS_PISOS = -1;

type Props = {
  config: Configuracao;
  /** reler = a mudança muda o agrupamento e o Revit precisa ler os níveis de novo. */
  aoMudar: (parcial: Partial<Configuracao>, reler: boolean, esperaMs?: number) => void;
  tiposDeCota: ItemDoProjeto[];
  quantasVistas: Record<keyof VistasDosFiltros, number>;
};

/** Seção "Configurações": como medir e agrupar, quais elementos, onde vão os filtros e o tipo da cota de nível. */
export function SecaoConfiguracoes({ config, aoMudar, tiposDeCota, quantasVistas }: Props) {
  const opcoesDeTipo = [
    { valor: PADRAO_DO_PROJETO, rotulo: "Padrão do projeto" },
    ...tiposDeCota.map((tipo) => ({ valor: tipo.id, rotulo: tipo.nome })),
  ];
  const existe = (id: number | null): id is number => id != null && tiposDeCota.some((tipo) => tipo.id === id);

  return (
    <>
      <Grupo titulo="Cota de topo">
        <Campo
          rotulo="Medir a partir de"
          explicacao="A cota de topo de cada elemento é medida deste ponto. Para a cota de nível mostrar o mesmo valor, use um tipo com a mesma Origem da elevação."
        >
          <Segmentado opcoes={referencias} valor={config.referencia} aoMudar={(referencia) => aoMudar({ referencia }, true)} rotuloAcessivel="Referência" />
        </Campo>
        <Campo rotulo="Precisão" ajuda="Topos que arredondam para a mesma cota viram um nível só.">
          <Segmentado
            opcoes={precisoes}
            valor={String(config.precisaoMm)}
            aoMudar={(valor) => aoMudar({ precisaoMm: Number(valor) }, true)}
            rotuloAcessivel="Precisão"
          />
        </Campo>
      </Grupo>

      <Grupo titulo="Elementos">
        <Campo rotulo="Pisos" ajuda="Pisos e lajes estruturais.">
          <Interruptor ligado={config.incluirPisos} aoMudar={(incluirPisos) => aoMudar({ incluirPisos }, true)} rotuloAcessivel="Incluir pisos" />
        </Campo>
        <Campo rotulo="Vigas" ajuda="Quadro estrutural com o Comentário de tipo abaixo.">
          <Interruptor ligado={config.incluirVigas} aoMudar={(incluirVigas) => aoMudar({ incluirVigas }, true)} rotuloAcessivel="Incluir vigas" />
        </Campo>
        <Campo
          rotulo="Comentário de tipo das vigas"
          ajuda="Só entra o Quadro estrutural cujo tipo tem este comentário (maiúsculas não importam)."
          apagado={!config.incluirVigas}
          idDoControle="comentarioDasVigas"
        >
          <EntradaDeTexto
            id="comentarioDasVigas"
            valor={config.comentarioDasVigas}
            aoMudar={(comentarioDasVigas) => aoMudar({ comentarioDasVigas }, true, 500)}
            invalida={config.incluirVigas && !config.comentarioDasVigas.trim()}
          />
        </Campo>
      </Grupo>

      <Grupo
        titulo="Filtros nas vistas"
        descricao="Os filtros de nível entram em todas as vistas dos tipos marcados, acima dos filtros que já existem nelas. Se o modelo de vista controla os filtros, vão no modelo."
      >
        {tiposDeVista.map((tipo) => (
          <Campo key={tipo.chave} rotulo={tipo.rotulo} ajuda={`${quantasVistas[tipo.chave] ?? 0} vista(s) no projeto`}>
            <Interruptor
              ligado={config.vistasDosFiltros[tipo.chave]}
              aoMudar={(ligado) => aoMudar({ vistasDosFiltros: { ...config.vistasDosFiltros, [tipo.chave]: ligado } }, false)}
              rotuloAcessivel={`Filtros em ${tipo.rotulo.toLowerCase()}`}
            />
          </Campo>
        ))}
      </Grupo>

      <Grupo titulo="Tipo da cota de nível">
        {tiposDeCota.length === 0 && (
          <Aviso tom="atencao">O projeto não tem tipos de cota de nível. Carregue um para criar as cotas.</Aviso>
        )}
        <Campo rotulo="Nos pisos">
          <Selecao
            opcoes={opcoesDeTipo}
            valor={existe(config.tipoDeCotaDosPisos) ? config.tipoDeCotaDosPisos : PADRAO_DO_PROJETO}
            aoMudar={(id) => aoMudar({ tipoDeCotaDosPisos: id === PADRAO_DO_PROJETO ? null : id }, false)}
            rotuloAcessivel="Tipo da cota nos pisos"
          />
        </Campo>
        <Campo rotulo="Nas vigas">
          <Selecao
            opcoes={[{ valor: MESMO_DOS_PISOS, rotulo: "O mesmo dos pisos" }, ...opcoesDeTipo.slice(1)]}
            valor={existe(config.tipoDeCotaDasVigas) ? config.tipoDeCotaDasVigas : MESMO_DOS_PISOS}
            aoMudar={(id) => aoMudar({ tipoDeCotaDasVigas: id === MESMO_DOS_PISOS ? null : id }, false)}
            rotuloAcessivel="Tipo da cota nas vigas"
          />
        </Campo>
      </Grupo>
    </>
  );
}
