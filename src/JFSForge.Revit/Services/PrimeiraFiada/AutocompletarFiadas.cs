using Autodesk.Revit.DB;
using JFSForge.Core.Fluxo;
using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Revit.Services.Fluxo;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>Parede que o autocompletar não completou, e por quê.</summary>
    internal sealed record ParedePulada(Wall Parede, string Motivo);

    internal sealed class ResultadoDoAutocompletar
    {
        public List<Wall> Completadas { get; } = new();
        public List<ParedePulada> Puladas { get; } = new();
        public List<string> Avisos { get; } = new();

        public bool Vazio => Completadas.Count == 0 && Puladas.Count == 0;
    }

    /// <summary>
    /// Autocompletar (docs/autocompletar.md): com a opção ligada (rodapé do Completar), <see cref="FiadasMudaram"/> roda
    /// isto depois de toda ferramenta que muda a 1ª/2ª fiada. Completa, com a pilha semeada, só as paredes em que as fiadas batem
    /// (<see cref="DecisaoDoAutocompletar"/>); parede já completada é refeita sem perguntar. Paredes sem a 1ª e a 2ª ainda
    /// não estão prontas: ficam de fora em silêncio. Abre a própria transação ("Autocompletar fiadas").
    /// </summary>
    internal static class AutocompletarFiadas
    {
        public const string NomeDaTransacao = "Autocompletar fiadas";

        /// <summary>
        /// Em desenvolvimento (10/12/2026): ainda não acompanha bem o fluxo de trabalho, então não roda, qualquer que seja a
        /// opção gravada no projeto, e a janela do Completar mostra o interruptor travado. Para religar: false.
        /// </summary>
        public static readonly bool EmDesenvolvimento = true;

        /// <summary>Null se está em desenvolvimento, se a opção está desligada ou se não havia parede para avaliar.</summary>
        public static ResultadoDoAutocompletar? Rodar(Document documento, IEnumerable<Wall> paredesTocadas)
        {
            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            if (EmDesenvolvimento || !configuracao.CompletarFiadas.Autocompletar)
                return null;
            var lista = paredesTocadas.Where(p => p.IsValidObject).GroupBy(p => p.Id).Select(g => g.First()).ToList();
            if (lista.Count == 0)
                return null;

            var paredes = ParedesDoComando.TentarLer(documento, lista, configuracao, out _);
            if (paredes == null)
                return null;

            var primeira = paredes.BlocosDaFiada(1);
            var segunda = paredes.BlocosDaFiada(2);
            var prontas = paredes.Processadas
                .Where(p => primeira.PorParede.ContainsKey(p.Eixo.Id) && segunda.PorParede.ContainsKey(p.Eixo.Id))
                .ToList();
            if (prontas.Count == 0)
                return null;

            var juntaCm = MedidasDoCompletar.JuntaCm(prontas, configuracao);
            var alturas = prontas.ToDictionary(p => p.Eixo.Id, MedidasDoCompletar.AlturaDaParedeCm);
            var grupos = AgrupamentoPorAltura.Agrupar(alturas, configuracao, juntaCm);
            var porId = prontas.ToDictionary(p => p.Eixo.Id);

            var resultado = new ResultadoDoAutocompletar();
            var completar = new List<(ParedeLida Parede, DecisaoDoAutocompletar Decisao)>();
            foreach (var grupo in grupos)
                foreach (var id in grupo.Paredes)
                {
                    if (!porId.TryGetValue(id, out var parede))
                        continue;
                    var interferencias = DetectorDeInterferencias.Detectar(documento, parede, grupo.AlturaCm);
                    var decisao = DecisaoDoAutocompletar.Avaliar(grupo.Calculo, interferencias, configuracao, juntaCm);
                    if (decisao.Completa)
                        completar.Add((parede, decisao));
                    else
                        resultado.Puladas.Add(new ParedePulada(parede.Parede, decisao.Motivo!));
                }
            if (completar.Count == 0)
                return resultado;

            using var transacao = new Transaction(documento, NomeDaTransacao);
            transacao.Start();

            // Parede já completada: as fiadas de cima não valem mais (a 1ª/2ª mudou) — refaz sem perguntar.
            var ids = completar.Select(c => c.Parede.Eixo.Id).ToHashSet();
            var daPrimeiraEDaSegunda = primeira.Todos.Concat(segunda.Todos).Select(b => b.Identificador).ToHashSet();
            paredes.Apagar(paredes.BlocosDeTodasAsFiadas().DasParedes(ids).Where(b => !daPrimeiraEDaSegunda.Contains(b.Identificador)).ToList());

            foreach (var (parede, decisao) in completar)
            {
                var fiadas = ComposicaoDeFiadas.Resolver(decisao.Pilha, configuracao, juntaCm);
                var copia = CopiadorDeFiadas.Copiar(documento, parede.Eixo.Id,
                    MedidasDoCompletar.IdsDosBlocos(primeira, parede.Eixo.Id), MedidasDoCompletar.IdsDosBlocos(segunda, parede.Eixo.Id), fiadas, configuracao.AlturaDaFiadaCm);
                resultado.Avisos.AddRange(copia.Avisos);
                resultado.Completadas.Add(parede.Parede);
            }
            RepositorioDoFluxo.Concluir(documento, resultado.Completadas, EtapaDaParede.Completar);

            if (transacao.Commit() != TransactionStatus.Committed)
            {
                // O Revit recusou: nada foi completado; as paredes viram avisos para completar à mão.
                resultado.Puladas.AddRange(resultado.Completadas.Select(p => new ParedePulada(p, "O Revit recusou o autocompletar — complete à mão.")));
                resultado.Completadas.Clear();
            }
            return resultado;
        }
    }
}
