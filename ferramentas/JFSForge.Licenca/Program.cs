using System.Globalization;
using JFSForge.Core.Seguranca;

// Ferramenta de emissão de licenças do JFS Forge (Camada 5). Reusa JFSForge.Core.
// Comandos: gerar-chaves | assinar | publica | conferir.

try
{
    return (args.Length == 0 ? "" : args[0].ToLowerInvariant()) switch
    {
        "gerar-chaves" => GerarChaves(args),
        "assinar" => Assinar(args),
        "publica" => Publica(args),
        "conferir" => Conferir(args),
        _ => Ajuda(),
    };
}
catch (Exception ex)
{
    Console.Error.WriteLine("ERRO: " + ex.Message);
    return 1;
}

// ---------------------------------------------------------------------------

static int GerarChaves(string[] args)
{
    var saidaPrivada = Opcao(args, "--saida-privada") ?? "chave-privada.b64";

    var (publicaSpki, privadaPkcs8) = AssinadorDeLicenca.GerarParDeChaves();
    var publicaBase64 = Convert.ToBase64String(publicaSpki);

    File.WriteAllText(saidaPrivada, Convert.ToBase64String(privadaPkcs8));

    Console.WriteLine("Par de chaves ECDSA P-256 gerado.");
    Console.WriteLine();
    Console.WriteLine("CHAVE PRIVADA (SEGREDO — guarde em local seguro, NUNCA commite):");
    Console.WriteLine("  " + Path.GetFullPath(saidaPrivada));
    Console.WriteLine();
    Console.WriteLine("CHAVE PÚBLICA (cole em ChavePublicaLicenca.Base64 no JFSForge.Core):");
    Console.WriteLine();
    Console.WriteLine("  " + publicaBase64);
    Console.WriteLine();
    return 0;
}

static int Assinar(string[] args)
{
    var arquivoPrivada = Exigir(args, "--privada");
    var impressao = Exigir(args, "--impressao");
    var validadeTexto = Exigir(args, "--validade");
    var cliente = Opcao(args, "--cliente") ?? "";
    var saida = Opcao(args, "--saida") ?? "licenca.lic";

    var privadaPkcs8 = Convert.FromBase64String(File.ReadAllText(arquivoPrivada).Trim());

    // --validade yyyy-MM-dd → válido ATÉ o fim desse dia (23:59:59 UTC).
    var dia = DateTime.ParseExact(validadeTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
    var validade = DateTime.SpecifyKind(dia.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Utc);

    var licenca = new Licenca(impressao, validade, DateTime.UtcNow, cliente);
    File.WriteAllText(saida, AssinadorDeLicenca.Assinar(licenca, privadaPkcs8));

    Console.WriteLine($"Licença gravada em {Path.GetFullPath(saida)}");
    Console.WriteLine($"  impressão : {impressao}");
    Console.WriteLine($"  validade  : {validade:yyyy-MM-dd HH:mm:ss} UTC");
    Console.WriteLine($"  cliente   : {cliente}");
    Console.WriteLine();
    Console.WriteLine("Instale no cliente em: %ProgramData%\\JFSForge\\licenca.lic");
    return 0;
}

static int Publica(string[] args)
{
    var arquivoPrivada = Exigir(args, "--privada");
    var privadaPkcs8 = Convert.FromBase64String(File.ReadAllText(arquivoPrivada).Trim());

    using var ecdsa = System.Security.Cryptography.ECDsa.Create();
    ecdsa.ImportPkcs8PrivateKey(privadaPkcs8, out _);
    Console.WriteLine(Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo()));
    return 0;
}

static int Conferir(string[] args)
{
    var publicaBase64 = Opcao(args, "--publica") ?? ChavePublicaLicenca.Base64;
    var impressao = Exigir(args, "--impressao");
    var arquivoLic = Opcao(args, "--lic") ?? "licenca.lic";

    if (string.IsNullOrEmpty(publicaBase64))
    {
        Console.Error.WriteLine("Sem chave pública: passe --publica <base64> (ou configure ChavePublicaLicenca.Base64).");
        return 1;
    }

    var conteudo = File.ReadAllText(arquivoLic);
    var publica = Convert.FromBase64String(publicaBase64.Trim());
    var r = VerificadorDeLicenca.Verificar(conteudo, publica, impressao, DateTime.UtcNow);

    Console.WriteLine($"Estado: {r.Estado}");
    if (r.Licenca is { } lic)
        Console.WriteLine($"  validade {lic.ValidadeUtc:yyyy-MM-dd HH:mm:ss} UTC | cliente '{lic.Cliente}'");
    return r.Estado == EstadoLicenca.Valida ? 0 : 2;
}

static int Ajuda()
{
    Console.WriteLine("""
        jfsforge-licenca — emissão de licenças (Camada 5)

        gerar-chaves [--saida-privada chave-privada.b64]
            Gera o par ECDSA P-256. Imprime a PÚBLICA (cole em ChavePublicaLicenca.Base64)
            e grava a PRIVADA num arquivo (segredo — não commite).

        assinar --privada <arq> --impressao <hex> --validade <yyyy-MM-dd>
                [--cliente "Nome"] [--saida licenca.lic]
            Assina um .lic para a máquina (impressão) e validade dadas.

        publica --privada <arq>
            Reimprime a chave pública (SPKI base64) a partir da privada.

        conferir --impressao <hex> [--lic licenca.lic] [--publica <base64>]
            Confere um .lic (como o plugin faria). Sem --publica usa ChavePublicaLicenca.Base64.
        """);
    return 0;
}

// --- argumentos simples: --chave valor ---
static string? Opcao(string[] args, string nome)
{
    var i = Array.IndexOf(args, nome);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static string Exigir(string[] args, string nome) =>
    Opcao(args, nome) ?? throw new ArgumentException($"Faltou {nome}");
