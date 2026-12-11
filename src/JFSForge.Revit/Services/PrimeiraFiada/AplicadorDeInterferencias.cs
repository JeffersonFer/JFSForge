using Autodesk.Revit.DB;
using JFSForge.Revit.Services.Elevacoes;
using JFSForge.Core.PrimeiraFiada.Completar;
using JFSForge.Core.PrimeiraFiada.Geometria;
using JFSForge.Core.PrimeiraFiada.Nos;

namespace JFSForge.Revit.Services.PrimeiraFiada
{
    /// <summary>
    /// Aplica as interferências (laje/patamar) depois que o <see cref="CopiadorDeFiadas"/> lançou as fiadas (D19), <b>só no
    /// trecho onde cada laje cruza</b> (a parede não é dividida — a mesma fiada pode ter blocos cortados num pedaço e
    /// inteiros no outro). O modo "nascer sobre a laje" já veio resolvido nas cotas das fiadas (<see cref="ComposicaoDeFiadas"/>)
    /// e aqui só preenche o vazio; o modo "cortar" recorta os blocos em torno da laje mantendo os topos das fiadas alinhados
    /// (sem degrau): abaixo corta na face inferior, dentro remove, acima sobe e corta até o topo natural. Roda na transação aberta.
    /// </summary>
    internal static class AplicadorDeInterferencias
    {
        /// <summary>Abaixo disto o pedaço de bloco é desprezível (a laje encosta na base/no topo da fiada): não cria o pedaço.</summary>
        private const double CorteMinimoCm = 0.5;

        /// <summary>Faixas coladas (arredondamento) não contam como sobreposição com a laje.</summary>
        private const double ToleranciaCm = 0.5;

        /// <summary>
        /// Corta a parede em torno das lajes "cortar", <b>só no trecho</b> em que cada laje cruza, mantendo os topos das
        /// fiadas alinhados (sem degrau na modulação). Em cada fiada que a laje atravessa: o pedaço <b>abaixo</b> da laje é
        /// cortado na face inferior (menos a junta); a fiada que fica <b>inteira dentro</b> da laje some; o pedaço <b>acima</b>
        /// é subido para o topo da laje + junta e cortado para encostar no topo natural do bloco. Quando a laje fica no meio
        /// de uma fiada, o bloco vira dois (um embaixo, um em cima). Devolve o saldo de blocos (criados − removidos).
        /// </summary>
        public static int Cortar(
            Document documento, ParedeLida parede,
            IReadOnlyList<Interferencia> interferencias, IReadOnlyDictionary<string, ModoDeInterferencia> modos,
            IReadOnlyList<FiadaPlanejada> fiadas, IReadOnlyDictionary<int, IReadOnlyList<ElementId>> blocosPorFiada,
            double alturaDaFiadaCm, double juntaCm, List<string> avisos)
        {
            var saldo = 0;

            foreach (var interferencia in interferencias)
            {
                if (ModoDe(interferencia, modos) != ModoDeInterferencia.Cortar)
                    continue;

                var (inicioCm, fimCm) = TrechoDaInterferencia(documento, interferencia, parede.Eixo);
                var tratou = false;
                var faltouParametro = false;

                for (var indice = 0; indice < fiadas.Count; indice++)
                {
                    var fiada = fiadas[indice];
                    if (fiada.Numero < 3 || !blocosPorFiada.TryGetValue(fiada.Numero, out var idsDaFiada))
                        continue;

                    var baseCm = fiada.BaseCm;
                    var proximaBaseCm = indice + 1 < fiadas.Count ? fiadas[indice + 1].BaseCm : baseCm + alturaDaFiadaCm;
                    var topoDoBlocoCm = proximaBaseCm - juntaCm; // topo natural do bloco (junta até a fiada de cima)

                    // Sem sobreposição com a laje: fiada intacta.
                    if (interferencia.TopoCm <= baseCm + ToleranciaCm || interferencia.BaseCm >= topoDoBlocoCm - ToleranciaCm)
                        continue;

                    var noTrecho = BlocosNoTrecho(documento, idsDaFiada, parede.Eixo, inicioCm, fimCm);
                    if (noTrecho.Count == 0)
                        continue;

                    var alturaAbaixoCm = Math.Round(interferencia.BaseCm - juntaCm - baseCm, 1);
                    var alturaAcimaCm = Math.Round(topoDoBlocoCm - (interferencia.TopoCm + juntaCm), 1);
                    var temAbaixo = interferencia.BaseCm > baseCm + ToleranciaCm && alturaAbaixoCm >= CorteMinimoCm;
                    var temAcima = interferencia.TopoCm < topoDoBlocoCm - ToleranciaCm && alturaAcimaCm >= CorteMinimoCm;
                    tratou = true;

                    var subidaInterna = LeitorDeParedes.EmUnidadesInternas(interferencia.TopoCm + juntaCm - baseCm);

                    if (temAbaixo && temAcima)
                    {
                        // Laje no meio da fiada: o pedaço de cima é uma cópia subida; o de baixo é o bloco original cortado.
                        var copias = ElementTransformUtils.CopyElements(documento, noTrecho.Select(bloco => bloco.Id).ToList(), new XYZ(0, 0, subidaInterna));
                        saldo += copias.Count;
                        faltouParametro |= !AjustarAltura(documento, copias, alturaAcimaCm);
                        faltouParametro |= !CortarBlocos(noTrecho, alturaAbaixoCm);
                    }
                    else if (temAbaixo)
                    {
                        faltouParametro |= !CortarBlocos(noTrecho, alturaAbaixoCm);
                    }
                    else if (temAcima)
                    {
                        // Sobe o bloco para encostar no topo da laje + junta e corta para o topo natural (sem degrau).
                        foreach (var bloco in noTrecho)
                            ElementTransformUtils.MoveElement(documento, bloco.Id, new XYZ(0, 0, subidaInterna));
                        faltouParametro |= !CortarBlocos(noTrecho, alturaAcimaCm);
                    }
                    else
                    {
                        // Fiada inteira dentro da laje: some no trecho.
                        var ids = noTrecho.Select(bloco => bloco.Id).ToList();
                        documento.Delete(ids);
                        saldo -= ids.Count;
                    }
                }

                if (!tratou)
                    avisos.Add($"{NomesDasParedes.De(documento, parede.Eixo.Id)}: a laje em {interferencia.BaseCm:0.#}–{interferencia.TopoCm:0.#} cm não caiu em nenhuma fiada nova (ou nenhum bloco no trecho); nada cortado.");
                else if (faltouParametro)
                    avisos.Add($"{NomesDasParedes.De(documento, parede.Eixo.Id)}: algum bloco no trecho da laje em {interferencia.BaseCm:0.#} cm não tem SP_H_* (ou é só leitura); corte incompleto.");
            }

            return saldo;
        }

        /// <summary>Corta (altura do bloco, cm) os blocos; false se nenhum tinha parâmetro de altura.</summary>
        private static bool CortarBlocos(IReadOnlyList<FamilyInstance> blocos, double alturaCm)
        {
            var alturaInterna = LeitorDeParedes.EmUnidadesInternas(alturaCm);
            return blocos.Count(bloco => DefinirAltura(bloco, alturaInterna)) > 0;
        }

        /// <summary>Corta (altura do bloco, cm) os blocos por id; false se nenhum tinha parâmetro de altura.</summary>
        private static bool AjustarAltura(Document documento, ICollection<ElementId> ids, double alturaCm)
        {
            var alturaInterna = LeitorDeParedes.EmUnidadesInternas(alturaCm);
            var ajustou = false;
            foreach (var id in ids)
                if (documento.GetElement(id) is FamilyInstance bloco && DefinirAltura(bloco, alturaInterna))
                    ajustou = true;
            return ajustou;
        }

        /// <summary>
        /// Preenche o vazio das interferências "nascer sobre a laje": a parede inteira já subiu (cotas resolvidas no Core),
        /// então aqui lançamos as fiadas de preenchimento abaixo da que nasceu. Fora do trecho elas ficam cheias; dentro do
        /// trecho a laje ocupa o espaço, então as fiadas no nível dela somem e a que a cruza é cortada na face inferior.
        /// Devolve quantos blocos ficaram (criados menos os removidos no trecho).
        /// </summary>
        public static int Nascer(
            Document documento, ParedeLida parede, IReadOnlyList<Preenchimento> preenchimentos,
            IReadOnlyList<ElementId> blocosDaPrimeira, IReadOnlyList<ElementId> blocosDaSegunda,
            double alturaDaFiadaCm, double juntaCm, List<string> avisos)
        {
            var criados = 0;

            foreach (var preenchimento in preenchimentos)
            {
                var fiadas = preenchimento.Fiadas.Select(fiada => fiada.Fiada).ToList();
                var resultado = CopiadorDeFiadas.Copiar(documento, parede.Eixo.Id, blocosDaPrimeira, blocosDaSegunda, fiadas, alturaDaFiadaCm);
                criados += resultado.BlocosCriados;
                avisos.AddRange(resultado.Avisos);

                var (inicioCm, fimCm) = TrechoDaInterferencia(documento, preenchimento.Interferencia, parede.Eixo);

                foreach (var fiada in preenchimento.Fiadas)
                {
                    // Fora e dentro do trecho iguais: o copiador já deixou certo.
                    if (fiada.AlturaNoTrechoCm >= fiada.AlturaCm - 1e-6)
                        continue;

                    if (!resultado.BlocosPorFiada.TryGetValue(fiada.Fiada.Numero, out var blocos))
                        continue;

                    var noTrecho = BlocosNoTrecho(documento, blocos, parede.Eixo, inicioCm, fimCm);
                    var alturaDoBlocoCm = fiada.AlturaNoTrechoCm - juntaCm;

                    if (fiada.AlturaNoTrechoCm <= CorteMinimoCm || alturaDoBlocoCm <= CorteMinimoCm)
                    {
                        // A laje ocupa o trecho nessa fiada: sem preenchimento ali.
                        var ids = noTrecho.Select(bloco => bloco.Id).ToList();
                        if (ids.Count > 0)
                            documento.Delete(ids);
                        criados -= ids.Count;
                    }
                    else
                    {
                        var alturaInterna = LeitorDeParedes.EmUnidadesInternas(alturaDoBlocoCm);
                        foreach (var bloco in noTrecho)
                            DefinirAltura(bloco, alturaInterna);
                    }
                }
            }

            return criados;
        }

        /// <summary>Trecho [início, fim] (cm no eixo) onde a laje cruza a parede, relido da geometria do elemento.</summary>
        private static (double inicioCm, double fimCm) TrechoDaInterferencia(Document documento, Interferencia interferencia, EixoDeParede eixo)
        {
            var caixa = documento.GetElement(ElementIdDaInterferencia(interferencia))?.get_BoundingBox(null);
            if (caixa == null)
                return (0, eixo.ComprimentoCm); // sem geometria: corta a fiada toda (conservador)

            var (inicio, fim, _) = DetectorDeInterferencias.TrechoNaParede(caixa, eixo);
            return (inicio, fim);
        }

        /// <summary>Blocos cujo centro cai no trecho [início, fim] da laje (medido no eixo da parede).</summary>
        private static List<FamilyInstance> BlocosNoTrecho(Document documento, IReadOnlyList<ElementId> blocos, EixoDeParede eixo, double inicioCm, double fimCm)
        {
            var noTrecho = new List<FamilyInstance>();
            foreach (var id in blocos)
            {
                if (documento.GetElement(id) is not FamilyInstance bloco || bloco.Location is not LocationPoint ponto)
                    continue;

                var posicao = eixo.PosicaoDe(new Vetor2(LeitorDeParedes.EmCentimetros(ponto.Point.X), LeitorDeParedes.EmCentimetros(ponto.Point.Y)));
                if (posicao >= inicioCm - 1e-9 && posicao <= fimCm + 1e-9)
                    noTrecho.Add(bloco);
            }

            return noTrecho;
        }

        /// <summary>Preenche os parâmetros de altura do bloco (SP_H_*). False se a família não tiver nenhum editável.</summary>
        private static bool DefinirAltura(FamilyInstance bloco, double alturaInterna)
        {
            var ajustou = false;
            foreach (var nome in ParametrosDoBloco.AlturasDoBlocoDeAjuste)
            {
                var parametro = bloco.LookupParameter(nome);
                if (parametro is { IsReadOnly: false } && parametro.Set(alturaInterna))
                    ajustou = true;
            }

            return ajustou;
        }

        private static ElementId ElementIdDaInterferencia(Interferencia interferencia)
        {
            var texto = interferencia.Id;
            var separador = texto.LastIndexOf(':');
            return separador >= 0 && long.TryParse(texto[(separador + 1)..], out var valor) ? new ElementId(valor) : ElementId.InvalidElementId;
        }

        private static ModoDeInterferencia ModoDe(Interferencia interferencia, IReadOnlyDictionary<string, ModoDeInterferencia> modos)
            => modos != null && modos.TryGetValue(interferencia.Id, out var modo) ? modo : interferencia.Modo;
    }
}
