using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Existentes;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>Blocos de uma fiada lidos do modelo, também agrupados pela parede dona (geométrica, D6).</summary>
    internal sealed record BlocosLidos(List<BlocoExistente> Todos, Dictionary<string, List<BlocoExistente>> PorParede)
    {
        /// <summary>Blocos das paredes indicadas.</summary>
        public IEnumerable<BlocoExistente> DasParedes(IReadOnlySet<string> paredesIds)
            => PorParede.Where(item => paredesIds.Contains(item.Key)).SelectMany(item => item.Value);
    }

    /// <summary>
    /// O que todos os comandos de fiada (1ª Fiada, 2ª Fiada, Limpar parede) precisam antes de calcular: as paredes
    /// selecionadas já convertidas (eixo e espessura do núcleo), as vizinhas e os blocos existentes em volta.
    /// Mudou a forma de buscar vizinhas ou de ler blocos? Muda aqui, vale para todos.
    /// </summary>
    internal sealed class ParedesDoComando
    {
        private readonly Document documento;

        public ConfiguracaoPrimeiraFiada Configuracao { get; }

        /// <summary>Paredes que o comando vai tratar.</summary>
        public List<ParedeLida> Processadas { get; private set; }

        /// <summary>Paredes estruturais em volta: entram nos encontros, não recebem blocos.</summary>
        public List<ParedeLida> Vizinhas { get; private set; }

        /// <summary>Eixos de todas as paredes (processadas e vizinhas), pelo Id.</summary>
        public Dictionary<string, EixoDeParede> EixosPorId { get; }

        /// <summary>Avisos da leitura (paredes ignoradas etc.); os comandos acrescentam os seus.</summary>
        public List<string> Avisos { get; }

        public HashSet<string> IdsProcessados => Processadas.Select(parede => parede.Eixo.Id).ToHashSet();

        public Dictionary<string, ParedeLida> ProcessadasPorId => Processadas.ToDictionary(parede => parede.Eixo.Id);

        private ParedesDoComando(Document documento, ConfiguracaoPrimeiraFiada configuracao,
                                 List<ParedeLida> processadas, List<ParedeLida> vizinhas, List<string> avisos)
        {
            this.documento = documento;
            Configuracao = configuracao;
            Processadas = processadas;
            Vizinhas = vizinhas;
            Avisos = avisos;
            EixosPorId = processadas.Concat(vizinhas).ToDictionary(parede => parede.Eixo.Id, parede => parede.Eixo);
        }

        /// <summary>Lê as paredes selecionadas e as vizinhas. Null (e avisa) se nenhuma selecionada pôde ser lida.</summary>
        public static ParedesDoComando? Ler(Document documento, IEnumerable<Wall> selecionadas, ConfiguracaoPrimeiraFiada configuracao, string tituloDoComando)
        {
            var paredes = TentarLer(documento, selecionadas, configuracao, out var avisos);
            if (paredes == null)
                TaskDialog.Show(tituloDoComando, "Nenhuma das paredes selecionadas pôde ser lida.\n\n" + string.Join("\n", avisos));
            return paredes;
        }

        /// <summary>Como <see cref="Ler"/>, sem diálogo: null se nenhuma pôde ser lida, com o motivo em <paramref name="avisos"/>.</summary>
        public static ParedesDoComando? TentarLer(Document documento, IEnumerable<Wall> selecionadas, ConfiguracaoPrimeiraFiada configuracao, out List<string> avisos)
        {
            avisos = new List<string>();
            var lista = avisos;
            var processadas = selecionadas.Select(parede => LeitorDeParedes.Ler(parede, lista)).OfType<ParedeLida>().ToList();

            if (processadas.Count == 0)
                return null;

            var vizinhas = LeitorDeParedes.BuscarVizinhas(documento, processadas, configuracao)
                .Select(parede => LeitorDeParedes.Ler(parede, lista))
                .OfType<ParedeLida>()
                .ToList();

            return new ParedesDoComando(documento, configuracao, processadas, vizinhas, avisos);
        }

        /// <summary>Blocos da 1ª fiada (número 1) ou da 2ª (número 2) em volta das paredes processadas.</summary>
        public BlocosLidos BlocosDaFiada(int numeroDaFiada)
        {
            var alturaAcimaDaBase = (numeroDaFiada - 1) * Configuracao.AlturaDaFiadaCm;
            var blocos = LeitorDeBlocosExistentes.Ler(documento, Processadas, Configuracao.Tolerancias.MargemDeVizinhasCm, alturaAcimaDaBase);
            return Agrupar(blocos);
        }

        /// <summary>
        /// Paredes que tocam as vizinhas (segunda camada). Servem só para detectar o caso especial dos nós apertados (degrau na
        /// fachada, NosApertados): o outro encontro a 20 cm costuma estar numa parede que não é vizinha da processada.
        /// </summary>
        public List<EixoDeParede> SegundaCamada()
        {
            if (_segundaCamada != null)
                return _segundaCamada;
            var avisos = new List<string>();
            _segundaCamada = Vizinhas.Count == 0 ? new List<EixoDeParede>() : LeitorDeParedes.BuscarVizinhas(documento, Vizinhas, Configuracao)
                .Select(parede => LeitorDeParedes.Ler(parede, avisos))
                .OfType<ParedeLida>()
                .Select(parede => parede.Eixo)
                .Where(eixo => !EixosPorId.ContainsKey(eixo.Id))
                .GroupBy(eixo => eixo.Id).Select(grupo => grupo.First())
                .ToList();
            return _segundaCamada;
        }

        private List<EixoDeParede>? _segundaCamada;

        /// <summary>Blocos de todas as fiadas, da base ao topo de cada parede processada.</summary>
        public BlocosLidos BlocosDeTodasAsFiadas()
            => Agrupar(LeitorDeBlocosExistentes.LerTodasAsFiadas(documento, Processadas, Configuracao.Tolerancias.MargemDeVizinhasCm));

        /// <summary>Tira paredes das processadas e passa para vizinhas (puladas: os blocos delas viram restrição, D5).</summary>
        public void TornarVizinhas(IReadOnlySet<string> paredesIds)
        {
            Vizinhas = Vizinhas.Concat(Processadas.Where(parede => paredesIds.Contains(parede.Eixo.Id))).ToList();
            Processadas = Processadas.Where(parede => !paredesIds.Contains(parede.Eixo.Id)).ToList();
        }

        /// <summary>Apaga os blocos do modelo (dentro de uma transação aberta). Devolve quantos.</summary>
        public int Apagar(IEnumerable<BlocoExistente> blocos)
        {
            var ids = blocos.Select(bloco => new ElementId(long.Parse(bloco.Identificador))).ToList();
            if (ids.Count > 0)
                documento.Delete(ids);
            return ids.Count;
        }

        private BlocosLidos Agrupar(List<BlocoExistente> blocos)
            => new(blocos, BlocoExistente.PorParede(blocos, EixosPorId, Configuracao.Tolerancias));
    }
}
