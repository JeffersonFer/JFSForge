using Autodesk.Revit.DB;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.Agrupador;
using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Revit.Services.PrimeiraFiada;
using JFSForge.Revit.Services.ArmadorDeParedes;

namespace JFSForge.Revit.Services.Agrupador
{
    /// <summary>Quantos blocos a replicação apagou e criou em cada membro.</summary>
    internal sealed record ResultadoDaReplicacao(int Membros, int Apagados, int Criados, IReadOnlyList<string> Avisos);

    /// <summary>
    /// OK do modo de edição (G8/G11): os blocos da mestra (todas as fiadas) vão para cada membro. Os blocos que o membro
    /// tinha saem e entram as cópias da mestra levadas pelo referencial de cada parede:
    /// - membro não espelhado: copia e gira (o giro de 180° do sentido invertido entra no mesmo giro);
    /// - membro espelhado: espelha uma cópia no plano da mestra (eixo, ou meio da parede se o sentido é invertido) e
    ///   depois move e gira — o próprio Revit espelha as instâncias (famílias assimétricas inclusive).
    /// O aço horizontal (cintas, vergas, contravergas) vai junto, pelo mesmo caminho: o do membro sai, entra a cópia da
    /// mestra, marcada com o membro como dono (docs/aco-no-agrupador.md). A marca SP_CANALETA vai nos próprios blocos.
    /// Precisa de uma transação aberta.
    /// </summary>
    internal static class ReplicadorDeFamilia
    {
        public static ResultadoDaReplicacao Replicar(Document documento, FamiliaAvaliada familia, ConfiguracaoPrimeiraFiada configuracao)
        {
            var avisos = new List<string>();
            var mestra = Parede(documento, familia.MestraId);
            var lidaMestra = mestra == null ? null : LeitorDeParedes.Ler(mestra, avisos);
            if (lidaMestra == null)
                return new ResultadoDaReplicacao(0, 0, 0, new[] { "A mestra não pôde ser lida; nada foi replicado." });

            var porDono = DonoDoAco.PorDono(documento);
            var acoDaMestra = LimpadorDeParedes.AcosDaParede(documento, mestra!, porDono);
            DonoDoAco.Marcar(acoDaMestra, mestra!); // barra sem marca (à mão, projeto antigo) fica com a parede onde está
            var blocosDaMestra = BlocosDaParede(documento, mestra!, configuracao);
            blocosDaMestra.AddRange(acoDaMestra.Select(aco => aco.Id));
            var referencialDaMestra = Referencial(lidaMestra);
            int membros = 0, apagados = 0, criados = 0;

            foreach (var membro in familia.Paredes.Where(p => p.Estado == EstadoDaParede.Membro))
            {
                var parede = Parede(documento, membro.Id);
                var lida = parede == null ? null : LeitorDeParedes.Ler(parede, avisos);
                if (lida == null)
                {
                    avisos.Add($"{NomesDasParedes.De(documento, membro.Id)} não pôde ser lida; ficou como estava.");
                    continue;
                }

                var antigos = BlocosDaParede(documento, parede!, configuracao);
                antigos.AddRange(LimpadorDeParedes.AcosDaParede(documento, parede!, porDono).Select(aco => aco.Id));
                if (antigos.Count > 0)
                    documento.Delete(antigos);
                apagados += antigos.Count;

                if (blocosDaMestra.Count > 0)
                {
                    var copias = Copiar(documento, blocosDaMestra, referencialDaMestra, Referencial(lida), familia.ComprimentoCm, membro);
                    criados += copias.Count;
                    DonoDoAco.Marcar(copias.Select(documento.GetElement).OfType<FamilyInstance>().Where(ParametrosDoAco.EhAcoHorizontal), parede!);
                }
                membros++;
            }

            return new ResultadoDaReplicacao(membros, apagados, criados, avisos);
        }

        private static ICollection<ElementId> Copiar(Document documento, List<ElementId> blocos, ReferencialDaParede mestra, ReferencialDaParede membro,
                                  double comprimentoCm, ParedeAvaliada avaliada)
        {
            ICollection<ElementId> copias;
            TransformacaoDeMembro rigida;

            if (avaliada.Espelhada)
            {
                // Espelha no referencial da mestra: (u, −v) no mesmo sentido; (L − u, v) no invertido.
                var origem = avaliada.Sentido == Sentido.Mesmo ? mestra.Inicio : mestra.Inicio + mestra.Direcao.Unitario * (comprimentoCm / 2);
                var normal = avaliada.Sentido == Sentido.Mesmo ? mestra.Normal : mestra.Direcao.Unitario;
                var plano = Plane.CreateByNormalAndOrigin(Xyz(normal, 0), Xyz(origem, Cm(mestra.BaseCm)));
                copias = ElementTransformUtils.MirrorElements(documento, blocos, plano, true);
                rigida = new TransformacaoDeMembro(mestra, membro, comprimentoCm, Sentido.Mesmo, espelhada: false);
            }
            else
            {
                copias = ElementTransformUtils.CopyElements(documento, blocos, XYZ.Zero);
                rigida = new TransformacaoDeMembro(mestra, membro, comprimentoCm, avaliada.Sentido, espelhada: false);
            }

            // Parte rígida: leva o início da mestra ao lugar dele no membro e gira em volta desse ponto.
            var (destino, zDestino) = rigida.Ponto(mestra.Inicio, mestra.BaseCm);
            var direcaoNoMembro = rigida.Direcao(mestra.Direcao.Unitario);
            var angulo = Math.Atan2(direcaoNoMembro.Y, direcaoNoMembro.X) - Math.Atan2(mestra.Direcao.Unitario.Y, mestra.Direcao.Unitario.X);

            var deslocamento = Xyz(destino - mestra.Inicio, Cm(zDestino - mestra.BaseCm));
            if (!deslocamento.IsZeroLength())
                ElementTransformUtils.MoveElements(documento, copias, deslocamento);
            if (Math.Abs(angulo) > 1e-9)
            {
                var pivo = Xyz(destino, 0);
                ElementTransformUtils.RotateElements(documento, copias, Line.CreateBound(pivo, pivo + XYZ.BasisZ), angulo);
            }
            return copias;
        }

        /// <summary>Blocos (todas as fiadas) cujo dono geométrico é a parede (D6).</summary>
        internal static List<ElementId> BlocosDaParede(Document documento, Wall parede, ConfiguracaoPrimeiraFiada configuracao)
        {
            var paredes = ParedesDoComando.TentarLer(documento, new[] { parede }, configuracao, out _);
            var id = LeitorDeParedes.IdDoEixo(parede);
            if (paredes == null || !paredes.BlocosDeTodasAsFiadas().PorParede.TryGetValue(id, out var blocos))
                return new List<ElementId>();
            return blocos
                .Select(b => long.TryParse(b.Identificador, out var valor) ? new ElementId(valor) : ElementId.InvalidElementId)
                .Where(e => e != ElementId.InvalidElementId && documento.GetElement(e) != null)
                .ToList();
        }

        private static ReferencialDaParede Referencial(ParedeLida parede) =>
            new(parede.Eixo.Inicio, parede.Eixo.Fim - parede.Eixo.Inicio, parede.CotaDaBaseCm);

        private static Wall? Parede(Document documento, string id) =>
            long.TryParse(id, out var valor) ? documento.GetElement(new ElementId(valor)) as Wall : null;

        private static double Cm(double centimetros) => LeitorDeParedes.EmUnidadesInternas(centimetros);

        private static XYZ Xyz(Vetor2 vetorCm, double zInterno) => new(Cm(vetorCm.X), Cm(vetorCm.Y), zInterno);
    }
}
