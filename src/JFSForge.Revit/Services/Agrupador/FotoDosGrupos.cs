using System.Globalization;
using Autodesk.Revit.DB;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.Revit.Services.ArmadorDeParedes;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>Usa os tipos que já existem no destino ao copiar entre documentos (sem duplicar tipos).</summary>
    internal sealed class UsarTiposDoDestino : IDuplicateTypeNamesHandler
    {
        public DuplicateTypeAction OnDuplicateTypeNamesFound(DuplicateTypeNamesHandlerArgs args) => DuplicateTypeAction.UseDestinationTypes;

        public static CopyPasteOptions Opcoes()
        {
            var opcoes = new CopyPasteOptions();
            opcoes.SetDuplicateTypeNamesHandler(new UsarTiposDoDestino());
            return opcoes;
        }
    }

    /// <summary>
    /// Foto das paredes dos grupos para o modo de edição (G11; Cancelar = opção A, decidida 09/12). Não há mestra
    /// (decisão 09/12): qualquer instância pode ser editada, então a foto cobre os blocos de todas as paredes dos grupos e
    /// os das vizinhas encostadas nelas (todas as fiadas), num documento em memória, com uma impressão digital de cada um.
    /// Tirada de novo a cada rodada (depois de cada OK/Cancelar).
    /// - Cancelar: numa transação, apaga o que nasceu, devolve da cópia o que foi alterado/apagado (Ids novos — sem
    ///   efeito no processo) e volta nível e posição.
    /// - OK: <see cref="ParedesAlteradas"/> diz quais paredes mudaram — só essas famílias são replicadas.
    /// O aço horizontal das paredes de grupo (marca de dono, docs/aco-no-agrupador.md) entra junto com os blocos.
    /// </summary>
    internal sealed class FotoDosGrupos : IDisposable
    {
        private readonly Document _documento;
        private List<Wall> _paredes;
        private readonly ConfiguracaoPrimeiraFiada _configuracao;
        private readonly Document _copia;
        private readonly Dictionary<ElementId, string> _impressoes = new();
        private readonly Dictionary<ElementId, ElementId> _naCopia = new();
        private readonly Dictionary<string, (ElementId Nivel, XYZ Ponto)> _origem = new();

        /// <summary>Blocos de cada parede (dono geométrico) na hora da foto, por Id da parede.</summary>
        private readonly Dictionary<string, HashSet<ElementId>> _daParede = new();
        private readonly Dictionary<ElementId, string> _paredeDoBloco = new();
        private readonly HashSet<ElementId> _acos = new();

        public int Quantidade => _impressoes.Count;

        private FotoDosGrupos(Document documento, List<Wall> paredes, ConfiguracaoPrimeiraFiada configuracao, Document copia)
        {
            _documento = documento;
            _paredes = paredes;
            _configuracao = configuracao;
            _copia = copia;
        }

        /// <summary>O elemento estava no escopo quando a foto foi tirada.</summary>
        public bool Contem(ElementId id) => _impressoes.ContainsKey(id);

        /// <summary>O elemento era uma barra de aço horizontal na hora da foto (vale para os já apagados).</summary>
        public bool EhAco(ElementId id) => _acos.Contains(id);

        /// <summary>Parede de grupo dona do bloco na hora da foto; null se era de uma vizinha (ou não estava no escopo).</summary>
        public string? ParedeDe(ElementId id) => _paredeDoBloco.TryGetValue(id, out var parede) ? parede : null;

        /// <summary>
        /// As paredes foram recriadas pelo Revit (Concluir do Editar grupo): o escopo passa a ser o das novas, e o que a
        /// foto sabia de cada antiga vai para a nova (<paramref name="deAntigaParaNova"/>: Id antigo → Id novo).
        /// Os blocos não estão nos grupos, então as impressões e a cópia continuam valendo.
        /// </summary>
        public void TrocarParedes(List<Wall> paredes, IReadOnlyDictionary<string, string> deAntigaParaNova)
        {
            _paredes = paredes;
            foreach (var (antiga, ids) in _daParede.ToList())
                if (deAntigaParaNova.TryGetValue(antiga, out var nova) && nova != antiga)
                {
                    _daParede.Remove(antiga);
                    _daParede[nova] = ids;
                }
            foreach (var (bloco, antiga) in _paredeDoBloco.ToList())
                if (deAntigaParaNova.TryGetValue(antiga, out var nova))
                    _paredeDoBloco[bloco] = nova;
        }

        /// <summary>Tira a foto. Não mexe no projeto (a cópia vai para um documento novo, só em memória).</summary>
        public static FotoDosGrupos Tirar(Autodesk.Revit.ApplicationServices.Application aplicacao, Document documento,
                                           List<Wall> paredes, ConfiguracaoPrimeiraFiada configuracao)
        {
            var copia = aplicacao.NewProjectDocument(UnitSystem.Metric);
            var foto = new FotoDosGrupos(documento, paredes, configuracao, copia);

            var (blocos, porParede) = foto.LerEscopo();
            foreach (var bloco in blocos)
            {
                foto._impressoes[bloco.Id] = Impressao(bloco);
                if (ParametrosDoAco.EhAcoHorizontal(bloco))
                    foto._acos.Add(bloco.Id);
                foto._origem[Chave(bloco)] = (bloco.LevelId, (bloco.Location as LocationPoint)?.Point ?? XYZ.Zero);
            }
            foreach (var (parede, ids) in porParede)
            {
                foto._daParede[parede] = ids;
                foreach (var id in ids)
                    foto._paredeDoBloco[id] = parede;
            }
            if (blocos.Count == 0)
                return foto;

            var porChave = blocos.GroupBy(Chave).ToDictionary(g => g.Key, g => g.First().Id);
            using var transacao = new Transaction(copia, "Foto dos grupos");
            transacao.Start();
            var copiados = ElementTransformUtils.CopyElements(documento, blocos.Select(b => b.Id).ToList(), copia,
                Transform.Identity, UsarTiposDoDestino.Opcoes());
            transacao.Commit();

            // CopyElements não garante a ordem: casa pela chave (tipo + posição + orientação).
            foreach (var id in copiados)
                if (copia.GetElement(id) is FamilyInstance copiado && porChave.TryGetValue(Chave(copiado), out var original))
                    foto._naCopia[original] = id;
            return foto;
        }

        /// <summary>Paredes cujos blocos mudaram desde a foto (nasceu, sumiu ou foi alterado algum bloco dela).</summary>
        public HashSet<string> ParedesAlteradas()
        {
            var (_, porParede) = LerEscopo();
            var alteradas = new HashSet<string>();
            foreach (var parede in _paredes.Select(LeitorDeParedes.IdDoEixo))
            {
                var antes = _daParede.TryGetValue(parede, out var a) ? a : new HashSet<ElementId>();
                var agora = porParede.TryGetValue(parede, out var b) ? b : new HashSet<ElementId>();
                if (!antes.SetEquals(agora) || agora.Any(id => _documento.GetElement(id) is not FamilyInstance bloco || Impressao(bloco) != _impressoes[id]))
                    alteradas.Add(parede);
            }
            return alteradas;
        }

        /// <summary>Volta o escopo ao estado da foto. Precisa de uma transação aberta no projeto. Devolve quantos mexeu.</summary>
        public int Restaurar()
        {
            var (atuais, _) = LerEscopo();

            var apagar = atuais.Where(b => !_impressoes.ContainsKey(b.Id)).Select(b => b.Id).ToList(); // nasceram no modo
            var trazerDeVolta = new List<ElementId>();
            foreach (var (id, impressao) in _impressoes)
            {
                var atual = _documento.GetElement(id) as FamilyInstance;
                if (atual != null && Impressao(atual) == impressao)
                    continue;
                if (atual != null)
                    apagar.Add(id); // alterado: sai e volta da cópia
                if (_naCopia.TryGetValue(id, out var naCopia))
                    trazerDeVolta.Add(naCopia);
            }

            if (apagar.Count > 0)
                _documento.Delete(apagar);
            if (trazerDeVolta.Count > 0)
            {
                var restaurados = ElementTransformUtils.CopyElements(_copia, trazerDeVolta, _documento, Transform.Identity, UsarTiposDoDestino.Opcoes());
                foreach (var id in restaurados)
                    if (_documento.GetElement(id) is FamilyInstance bloco && _origem.TryGetValue(Chave(bloco), out var origem))
                        VoltarAoNivel(bloco, origem.Nivel, origem.Ponto);
            }
            return apagar.Count + trazerDeVolta.Count;
        }

        public void Dispose()
        {
            if (_copia.IsValidObject)
                _copia.Close(false);
        }

        /// <summary>Blocos (todas as fiadas) das paredes e das vizinhas em volta delas, mais o aço das paredes; e os de cada parede.</summary>
        private (List<FamilyInstance> Todos, Dictionary<string, HashSet<ElementId>> PorParede) LerEscopo()
        {
            var paredes = _paredes.Count == 0 ? null : ParedesDoComando.TentarLer(_documento, _paredes, _configuracao, out _);
            if (paredes == null)
                return (new List<FamilyInstance>(), new Dictionary<string, HashSet<ElementId>>());

            var lidos = paredes.BlocosDeTodasAsFiadas();
            var todos = lidos.Todos.Select(b => Bloco(b.Identificador)).OfType<FamilyInstance>().ToList();
            var porParede = _paredes.Select(LeitorDeParedes.IdDoEixo).ToDictionary(
                id => id,
                id => lidos.PorParede.TryGetValue(id, out var blocos)
                    ? blocos.Select(b => Bloco(b.Identificador)?.Id).OfType<ElementId>().ToHashSet()
                    : new HashSet<ElementId>());

            // Aço horizontal das paredes de grupo (docs/aco-no-agrupador.md): entra na foto como os blocos — o Cancelar
            // devolve, e mexer numa barra conta como edição da parede dona.
            var porDono = DonoDoAco.PorDono(_documento);
            var vistos = todos.Select(b => b.Id).ToHashSet();
            foreach (var parede in _paredes.Where(p => p.IsValidObject))
            {
                var acos = LimpadorDeParedes.AcosDaParede(_documento, parede, porDono);
                todos.AddRange(acos.Where(aco => vistos.Add(aco.Id)));
                if (porParede.TryGetValue(LeitorDeParedes.IdDoEixo(parede), out var daParede))
                    daParede.UnionWith(acos.Select(aco => aco.Id));
            }
            return (todos, porParede);
        }

        private FamilyInstance? Bloco(string identificador) =>
            long.TryParse(identificador, out var id) ? _documento.GetElement(new ElementId(id)) as FamilyInstance : null;

        /// <summary>Reassocia ao nível original (o documento em memória tem outros níveis) e devolve o bloco ao ponto exato.</summary>
        private static void VoltarAoNivel(FamilyInstance bloco, ElementId nivel, XYZ ponto)
        {
            if (nivel != ElementId.InvalidElementId && bloco.LevelId != nivel &&
                bloco.get_Parameter(BuiltInParameter.FAMILY_LEVEL_PARAM) is { IsReadOnly: false } parametro)
                parametro.Set(nivel);
            if (bloco.Location is LocationPoint local && !local.Point.IsAlmostEqualTo(ponto))
                local.Point = ponto;
        }

        /// <summary>Tudo o que uma ferramenta pode mudar num bloco: tipo, posição, orientação, espelho e parâmetros editáveis.</summary>
        private static string Impressao(FamilyInstance bloco)
        {
            var parametros = bloco.Parameters.Cast<Parameter>()
                .Where(p => !p.IsReadOnly && p.HasValue)
                .Select(p => $"{p.Definition.Name}={Valor(p)}")
                .OrderBy(t => t, StringComparer.Ordinal);
            return $"{bloco.Symbol.Id.Value}|{Chave(bloco)}|{bloco.Mirrored}|{string.Join(";", parametros)}";
        }

        private static string Chave(FamilyInstance bloco)
        {
            var ponto = (bloco.Location as LocationPoint)?.Point ?? XYZ.Zero;
            return $"{bloco.Symbol.FamilyName}|{bloco.Symbol.Name}|{Xyz(ponto)}|{Xyz(bloco.FacingOrientation)}|{Xyz(bloco.HandOrientation)}";
        }

        private static string Valor(Parameter parametro) => parametro.StorageType switch
        {
            StorageType.Double => parametro.AsDouble().ToString("0.######", CultureInfo.InvariantCulture),
            StorageType.Integer => parametro.AsInteger().ToString(CultureInfo.InvariantCulture),
            StorageType.ElementId => parametro.AsElementId().Value.ToString(CultureInfo.InvariantCulture),
            _ => parametro.AsString() ?? "",
        };

        private static string Xyz(XYZ v) =>
            string.Create(CultureInfo.InvariantCulture, $"{v.X:0.####},{v.Y:0.####},{v.Z:0.####}");
    }
}
