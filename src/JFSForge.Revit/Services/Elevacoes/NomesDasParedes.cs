using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>
    /// Regra do plugin: toda mensagem ao usuário cita a parede pelo NOME DA ELEVAÇÃO dela (é como ele a encontra no
    /// projeto). Só quando a parede ainda não tem elevação é que aparece o Id, com o aviso.
    /// Monte uma vez por comando (lê os vínculos das elevações) e use quantas vezes quiser.
    /// </summary>
    public sealed class NomesDasParedes
    {
        private readonly Dictionary<long, string> _nomes = new();
        private readonly Dictionary<long, ElementId> _vistas = new();

        private NomesDasParedes(Document documento)
        {
            foreach (var conjunto in RepositorioDeElevacoes.Carregar(documento).Conjuntos.Where(c => c.Elevacao is not null))
            {
                if (documento.GetElement(new ElementId(conjunto.Elevacao!.Value)) is not View vista)
                    continue;
                foreach (var parede in conjunto.Paredes)
                {
                    _nomes[parede] = vista.Name;
                    _vistas[parede] = vista.Id;
                }
            }
        }

        // Cache curto: um comando pede o nome de muitas paredes seguidas (o leitor, cada aviso); ler os vínculos a cada
        // pedido seria desperdício. 5 s não deixa passar uma renomeação feita depois do comando.
        private static (Document Documento, DateTime Quando, NomesDasParedes Nomes)? _ultimo;

        public static NomesDasParedes Do(Document documento)
        {
            if (_ultimo is { } u && u.Documento.Equals(documento) && (DateTime.UtcNow - u.Quando).TotalSeconds < 5)
                return u.Nomes;
            var nomes = new NomesDasParedes(documento);
            _ultimo = (documento, DateTime.UtcNow, nomes);
            return nomes;
        }

        /// <summary>Nome da elevação da parede; sem elevação: "Parede sem elevação (Id …)".</summary>
        public string this[long id] => _nomes.TryGetValue(id, out var nome) ? nome : $"Parede sem elevação (Id {id})";

        public string this[ElementId id] => this[id.Value];

        public string this[Element parede] => this[parede.Id.Value];

        /// <summary>Id em texto (o que o Core e os leitores usam); se não for número, devolve como veio.</summary>
        public string this[string id] => long.TryParse(id, out var valor) ? this[valor] : id;

        public bool TemElevacao(long id) => _nomes.ContainsKey(id);

        /// <summary>A vista de elevação da parede (para abrir com duplo clique); null se não tem.</summary>
        public ElementId? Elevacao(long id) => _vistas.TryGetValue(id, out var vista) ? vista : null;

        /// <summary>Atalho para um nome só (lê os vínculos a cada chamada — em laço, use <see cref="Do"/>).</summary>
        public static string De(Document documento, ElementId id) => Do(documento)[id];

        public static string De(Document documento, string id) => Do(documento)[id];
    }
}
