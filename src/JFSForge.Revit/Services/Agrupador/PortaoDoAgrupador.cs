using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.Agrupador;
using JFSForge.Revit.Services.PrimeiraFiada;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>
    /// G12: por onde toda ferramenta passa as paredes selecionadas antes de trabalhar. Agrupador desligado = as paredes
    /// voltam como vieram. Ligado:
    /// - família com membro divergente → aviso e o comando é cancelado (o usuário resolve o grupo; o código não conserta);
    /// - não há mestra (decisão 09/12): qualquer instância passa; a replicação acontece no OK do editor de grupos.
    /// </summary>
    internal static class PortaoDoAgrupador
    {
        /// <summary>Paredes a processar, ou null se o comando deve ser cancelado.</summary>
        public static List<Wall>? Resolver(UIDocument documentoDaInterface, IReadOnlyList<Wall> selecionadas, string titulo)
        {
            var documento = documentoDaInterface.Document;
            var dados = RepositorioDoAgrupador.Carregar(documento);
            if (!dados.Ligado)
                return selecionadas.ToList();

            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            return Resolver(documentoDaInterface, selecionadas, titulo, LeitorDeFamilias.Ler(documento, configuracao, dados));
        }

        /// <summary>
        /// Fase 4 — portão das ferramentas da modulação (1ª, 2ª, nós, Completar, Compatibilizar, Armador de Paredes). Além
        /// do bloqueio por divergência:
        /// - uma instância por grupo (<paramref name="umaPorGrupo"/>): as outras recebem a mudança pela replicação no OK;
        /// - com parede de grupo no trabalho, o editor de grupos abre sozinho ANTES da ferramenta mexer, para a foto da
        ///   rodada pegar o estado de antes (o OK replica, o Cancelar desfaz).
        /// Null = cancelar o comando.
        /// </summary>
        public static List<Wall>? ResolverParaFiadas(UIDocument documentoDaInterface, IReadOnlyList<Wall> selecionadas, string titulo, bool umaPorGrupo = true)
        {
            var documento = documentoDaInterface.Document;
            var dados = RepositorioDoAgrupador.Carregar(documento);
            if (!dados.Ligado)
                return selecionadas.ToList();

            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            var leitura = LeitorDeFamilias.Ler(documento, configuracao, dados);
            var paredes = Resolver(documentoDaInterface, selecionadas, titulo, leitura);
            if (paredes == null)
                return null;

            FamiliaLida? FamiliaDe(Wall parede)
            {
                var id = LeitorDeParedes.IdDoEixo(parede);
                return leitura.ComRepeticao.FirstOrDefault(f => f.Avaliada.Parede(id) is not null);
            }

            if (umaPorGrupo)
            {
                var vistas = new HashSet<FamiliaLida>();
                var tiradas = new List<string>();
                var ficam = new List<Wall>();
                foreach (var parede in paredes)
                {
                    var familia = FamiliaDe(parede);
                    if (familia == null || vistas.Add(familia))
                        ficam.Add(parede);
                    else
                        tiradas.Add($"{NomesDasParedes.De(parede.Document, parede.Id)} (grupo {familia.Nome})");
                }
                if (tiradas.Count > 0)
                {
                    var aviso = new TaskDialog(titulo)
                    {
                        MainInstruction = "Uma parede por grupo",
                        MainContent = "Com o agrupador avançado ligado, cada grupo é trabalhado numa parede só; as outras recebem a " +
                                      "mudança quando você der OK no editor de grupos.\n\nFicam de fora agora:\n" + string.Join("\n", tiradas.Take(15)) +
                                      (tiradas.Count > 15 ? $"\n… e outras {tiradas.Count - 15}" : ""),
                        CommonButtons = TaskDialogCommonButtons.Cancel,
                    };
                    aviso.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Continuar com uma parede de cada grupo");
                    if (aviso.Show() != TaskDialogResult.CommandLink1)
                        return null;
                    paredes = ficam;
                }
            }

            if (SessaoDeEdicao.Ativa == null && paredes.Any(parede => FamiliaDe(parede) != null))
            {
                var motivo = SessaoDeEdicao.Iniciar(documentoDaInterface.Application, configuracao);
                if (motivo != null)
                {
                    TaskDialog.Show(titulo, "O editor de grupos não abriu, então a mudança não seria replicada nos grupos:\n" + motivo);
                    return null;
                }
            }

            return paredes;
        }

        /// <summary>
        /// As outras paredes dos grupos das processadas: vão receber a cópia dos blocos do representante, então os nós delas
        /// seguem a decisão dele (cadeia pelos grupos). Vazio com o agrupador desligado.
        /// </summary>
        public static List<JFSForge.Core.PrimeiraFiada.Modulacao.CopiaDeGrupo> CopiasDosRepresentantes(Document documento, IReadOnlySet<string> idsProcessados)
        {
            var copias = new List<JFSForge.Core.PrimeiraFiada.Modulacao.CopiaDeGrupo>();
            var dados = RepositorioDoAgrupador.Carregar(documento);
            if (!dados.Ligado)
                return copias;

            var configuracao = RepositorioDeConfiguracao.Carregar(documento).Configuracao;
            var leitura = LeitorDeFamilias.Ler(documento, configuracao, dados);
            foreach (var familia in leitura.ComRepeticao)
            {
                var representante = familia.Avaliada.Paredes.FirstOrDefault(parede => idsProcessados.Contains(parede.Id));
                if (representante == null)
                    continue;
                foreach (var parede in familia.Avaliada.Paredes.Where(parede => !idsProcessados.Contains(parede.Id)))
                    copias.Add(new(parede.Id, representante.Id, parede.Sentido != representante.Sentido));
            }
            return copias;
        }

        private static List<Wall>? Resolver(UIDocument documentoDaInterface, IReadOnlyList<Wall> selecionadas, string titulo, LeituraDoAgrupador leitura)
        {

            var resultado = new List<Wall>();
            var bloqueadas = new List<FamiliaLida>();

            foreach (var parede in selecionadas)
            {
                var id = LeitorDeParedes.IdDoEixo(parede);
                var familia = leitura.ComRepeticao.FirstOrDefault(f => f.Avaliada.Parede(id) is not null);
                if (familia is null)
                {
                    Acrescentar(resultado, parede);
                    continue;
                }

                if (familia.Avaliada.Bloqueada)
                {
                    if (!bloqueadas.Contains(familia))
                        bloqueadas.Add(familia);
                    continue;
                }

                Acrescentar(resultado, parede); // sem mestra: qualquer instância é editável (decisão 09/12)
            }

            if (bloqueadas.Count > 0)
            {
                AvisarBloqueio(documentoDaInterface, bloqueadas, titulo);
                return null;
            }

            return resultado;
        }

        /// <summary>Diz qual membro diverge e por quê, e oferece ir até ele.</summary>
        public static void AvisarBloqueio(UIDocument documentoDaInterface, IReadOnlyList<FamiliaLida> familias, string titulo)
        {
            var nomes = NomesDasParedes.Do(documentoDaInterface.Document);
            var texto = string.Join("\n\n", familias.Select(f => DescreverDivergencias(nomes, f)));
            var aviso = new TaskDialog(titulo)
            {
                MainInstruction = "Grupo com parede divergente: resolva antes de continuar",
                MainContent = "Desagrupe a parede divergente (ela vira única) ou torne-a um grupo próprio.\n\n" + texto,
                CommonButtons = TaskDialogCommonButtons.Close,
            };
            aviso.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Ir até as paredes divergentes");
            if (aviso.Show() != TaskDialogResult.CommandLink1)
                return;

            var ids = familias
                .SelectMany(f => f.Avaliada.Divergentes.Select(d => f.GrupoDaParede.TryGetValue(d.Id, out var g) ? g.Id : new ElementId(long.Parse(d.Id))))
                .ToList();
            documentoDaInterface.Selection.SetElementIds(ids);
            documentoDaInterface.ShowElements(ids);
        }

        public static string DescreverDivergencias(NomesDasParedes nomes, FamiliaLida familia) =>
            $"Grupo \"{familia.Nome}\":\n" +
            string.Join("\n", familia.Avaliada.Divergentes.Select(d => $"• {nomes[d.Id]}: {string.Join(" ", d.Divergencias)}"));

        private static void Acrescentar(List<Wall> lista, Wall parede)
        {
            if (!lista.Any(p => p.Id == parede.Id))
                lista.Add(parede);
        }
    }
}
