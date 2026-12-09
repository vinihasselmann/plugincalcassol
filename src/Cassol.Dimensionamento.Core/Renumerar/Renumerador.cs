using System.Globalization;
using System.Text.RegularExpressions;

namespace Cassol.Dimensionamento.Core.Renumerar;

// "Renumerar elementos" (docs/11-renumerar.md, 2026-12-03) — reproduz a rotina Dynamo referencias/RenomearElementos.dyn
// (nome do TIPO a partir dos parâmetros de seção + Marca de tipo), com a decisão D1 (viga I mantém _MS/_BA). Sem Revit.

public enum CategoriaElemento { Viga, Pilar, Laje }

/// <summary>Família tratada pela rotina (FAMILIES do .dyn) + as extensões do plugin (D9–D11, 2026-12-08).</summary>
/// <param name="Terceiro">Parâmetro do 3º número do nome (null = SEÇÃO-Altura − Apoio, como a rotina). Viga J: lado menor.</param>
/// <param name="Diametro">Parâmetro (cm) do tubo embutido → sufixo " Ø{mm}mm" (pilar com condutor pluvial).</param>
/// <param name="PrefixoNome">Prefixo do nome quando difere do Modelo (pilar R+PL → "R").</param>
public sealed record FamiliaRenumerar(string Nome, CategoriaElemento Categoria, string Modelo, string Largura, IReadOnlyList<string> Apoio,
                                      string? Terceiro = null, string? Diametro = null, string? PrefixoNome = null)
{
    public string Prefixo => PrefixoNome ?? Modelo;
}

/// <summary>Um tipo usado no modelo (≥ 1 instância). Parâmetros já convertidos: comprimento em cm; outros na unidade de
/// exibição (sobrecarga em kgf/m²); ausente = null.</summary>
public sealed record TipoLido
{
    public long Id { get; init; }
    public CategoriaElemento Categoria { get; init; }
    /// <summary>L, T, R, I (vigas), R (pilar), LP (laje).</summary>
    public string Modelo { get; init; } = "";
    /// <summary>Nome da família (para lajes: "Piso").</summary>
    public string Familia { get; init; } = "";
    public string NomeAtual { get; init; } = "";
    public string Marca { get; init; } = "";
    public int NPecas { get; init; }
    public IReadOnlyDictionary<string, double?> Parametros { get; init; } = new Dictionary<string, double?>();
    public IReadOnlyList<long> Instancias { get; init; } = Array.Empty<long>();
    /// <summary>Laje cujo LAJE-Sobrecarga existe mas está VAZIO (in loco, terreno…): a rotina lê 0 e a trata como laje;
    /// a janela esconde por padrão (D6, provisório).</summary>
    public bool SobrecargaVazia { get; init; }

    public double? P(string nome) => Parametros.TryGetValue(nome, out var v) ? v : null;
}

/// <summary>Resultado de uma linha da janela.</summary>
public sealed record LinhaRenumerar(TipoLido Tipo, string Marca, string? NomeNovo, string? Erro, bool Muda, IReadOnlyList<string> Avisos);

public static class Renumerador
{
    public const string SecaoAltura = "SEÇÃO-Altura";
    public const string Espessura = "Espessura-padrão";
    /// <summary>Pseudo-parâmetro: espessura da camada de capeamento do tipo de piso (cm), lida pelo LeitorRenumerar.
    /// D7 (usuário, 2026-12-04): LP = Espessura-padrão − capa REAL (5 ou 7…); a rotina subtraía 5 fixo (LA01 capa 7 → "LP28.5").</summary>
    public const string CapaLaje = "(camada de capeamento)";
    /// <summary>Capa da rotina (usada quando a camada não é lida).</summary>
    public const double CapaRotina = 5;
    public const string Sobrecarga = "LAJE-Sobrecarga";
    public const string VaoLaje = "LAJE-Vão";
    public const string AlvQuantidade = "ALVEOLO-Quantidade Preenchida";
    public const string AlvComprimento = "ALVEOLO-Comprimento Preenchido";
    public const string MesaSupAltura = "MESA SUPERIOR-Altura";
    public const string MesaSupLargura = "MESA SUPERIOR-Largura";
    public const string FamiliaPiso = "Piso";
    public const string AlturaLadoMenor = "SEÇÃO-Altura do Lado Menor";
    public const string DiametroCondutor = "CONDUTOR PLUVIAL-Diâmetro";

    /// <summary>Caracteres que o Revit não aceita em nomes de tipo.</summary>
    public static readonly char[] CaracteresProibidos = { '\\', ':', '{', '}', '[', ']', '|', ';', '<', '>', '?', '`', '~' };

    public static readonly IReadOnlyList<FamiliaRenumerar> Familias = new[]
    {
        new FamiliaRenumerar("CASSOL-PREO-Viga-L", CategoriaElemento.Viga, "L", "SEÇÃO-Largura", new[] { "ASSENTO-Altura" }),
        new FamiliaRenumerar("CASSOL-PREO-Viga-T", CategoriaElemento.Viga, "T", "ALMA-Largura", new[] { "MESA SUPERIOR-Altura", "ABA SUPERIOR-Altura" }),
        new FamiliaRenumerar("CASSOL-PREO-Viga-R", CategoriaElemento.Viga, "R", "SEÇÃO-Largura", Array.Empty<string>()),
        new FamiliaRenumerar("CASSOL-PREO-Viga-I", CategoriaElemento.Viga, "I", "MESA INFERIOR-Largura", Array.Empty<string>()),
        new FamiliaRenumerar("CASSOL-PREO-Pilar-R", CategoriaElemento.Pilar, "R", "SEÇÃO-Largura", Array.Empty<string>()),
        // Extensões do plugin (não existem na rotina Dynamo; docs/11 D9–D11, 2026-12-08). Telha W e domo NÃO entram.
        new FamiliaRenumerar("CASSOL-PREO-Viga-J", CategoriaElemento.Viga, "J", "SEÇÃO-Largura", Array.Empty<string>(), Terceiro: AlturaLadoMenor),
        new FamiliaRenumerar("CASSOL-PREO-Viga-U", CategoriaElemento.Viga, "U", "SEÇÃO-Largura", Array.Empty<string>()),
        new FamiliaRenumerar("CASSOL-PREO-Pilar-R+PL", CategoriaElemento.Pilar, "R+PL", "SEÇÃO-Largura", Array.Empty<string>(),
                             Diametro: DiametroCondutor, PrefixoNome: "R"),
    };

    /// <summary>Parâmetros a ler de cada tipo da família (o leitor do Revit usa esta lista).</summary>
    public static IReadOnlyList<string> ParametrosDe(FamiliaRenumerar f) =>
        new[] { SecaoAltura, f.Largura }.Concat(f.Apoio)
            .Concat(new[] { f.Terceiro, f.Diametro }.OfType<string>()).Concat(f.Modelo == "I" && f.Categoria == CategoriaElemento.Viga
            ? new[] { MesaSupAltura, MesaSupLargura } : Array.Empty<string>()).Distinct().ToList();

    public static readonly IReadOnlyList<string> ParametrosLaje = new[] { Espessura, Sobrecarga, AlvQuantidade, AlvComprimento };

    /// <summary>Nome do tipo de piso de laje (rotina + D7): "LA02-LP20 SC=1000".</summary>
    public static string NomeLaje(string marca, double lpCm, double sc) => $"{marca}-LP{Fmt(lpCm)} SC={Fmt(sc)}";

    /// <summary>JA5 (usuário, 2026-12-08): laje com alvéolos preenchidos = tipo próprio "LA01-LP26.5+2AP69cm"
    /// (n alvéolos preenchidos com comprimento cm em cada apoio).</summary>
    public static string NomeLajeAlveolos(string marca, double lpCm, int n, double compCm) => $"{marca}-LP{Fmt(lpCm)}+{n}AP{Fmt(compCm)}cm";

    /// <summary>Nº de alvéolos preenchidos do tipo, se for um inteiro ≥ 1 (senão o tipo é uma laje sem preenchimento).</summary>
    public static int? AlveolosPreenchidos(double? q) =>
        q is double v && v >= 1 && Math.Abs(v - Math.Round(v)) < 1e-9 ? (int)Math.Round(v) : null;

    /// <summary>fmt(v) da rotina: round(v, 2); inteiro sem casas; senão até 2 casas sem zeros à direita.</summary>
    public static string Fmt(double v)
    {
        // round() do Python arredonda o valor binário EXATO (2.675 → 2.67; 0.125 → 0.12): decimal com 17 dígitos significativos
        decimal d = Math.Round(decimal.Parse(v.ToString("G17", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture),
                               2, MidpointRounding.ToEven);
        if (d == decimal.Truncate(d)) return decimal.Truncate(d).ToString(CultureInfo.InvariantCulture);
        return d.ToString("0.00", CultureInfo.InvariantCulture).TrimEnd('0').TrimEnd('.');
    }

    private static readonly Regex SufixoI = new(@"_(MS|BA)\d+(?:\.\d+)?cm", RegexOptions.Compiled);

    /// <summary>Nome calculado (rotina + D1) com a marca informada; ou o erro (o tipo fica como está).</summary>
    public static (string? Nome, string? Erro) Nome(TipoLido t, string marca)
    {
        marca = (marca ?? "").Trim();
        if (t.Categoria == CategoriaElemento.Laje)
        {
            if (t.P(Espessura) is not double esp || t.P(Sobrecarga) is not double sc)
                return (null, "parametro ausente (Espessura-padrão / LAJE-Sobrecarga)");
            if (marca.Length == 0) return (null, "Marca de tipo vazia");
            double lp = esp - (t.P(CapaLaje) ?? CapaRotina);                                            // D7
            if (AlveolosPreenchidos(t.P(AlvQuantidade)) is int na && t.P(AlvComprimento) is double comp && comp > 0)
                return (NomeLajeAlveolos(marca, lp, na, comp), null);                                      // JA5
            return (NomeLaje(marca, lp, sc), null);
        }
        var f = Familias.FirstOrDefault(x => x.Nome == t.Familia);
        if (f is null) return (null, $"família {t.Familia} não tratada");
        if (t.P(SecaoAltura) is not double h || t.P(f.Largura) is not double b)
            return (null, $"parametro de secao ausente (SECAO-Altura / {f.Largura})");
        string sufMarca = marca.Length > 0 ? "-" + marca : "";
        string tubo = "";
        if (f.Diametro is not null)                                                       // D11: " Ø150mm"
        {
            if (t.P(f.Diametro) is not double d || d <= 0) return (null, $"parametro ausente ({f.Diametro})");
            tubo = $" Ø{Fmt(d * 10)}mm";
        }
        if (f.Categoria == CategoriaElemento.Pilar)
            return ($"{f.Prefixo}-{Fmt(b)}x{Fmt(h)}cm{tubo}{sufMarca}", null);
        if (f.Terceiro is not null)                                                       // D9: viga J = lado menor
        {
            if (t.P(f.Terceiro) is not double h3) return (null, $"parametro de secao ausente ({f.Terceiro})");
            return ($"{f.Prefixo}{Fmt(h)}-{Fmt(b)}x{Fmt(h3)}cm{tubo}{sufMarca}", null);
        }
        double apoio = h;
        foreach (var p in f.Apoio)
        {
            if (t.P(p) is not double v) return (null, $"parametro de apoio ausente ({p})");
            apoio -= v;
        }
        string nome = $"{f.Modelo}{Fmt(h)}-{Fmt(b)}x{Fmt(apoio)}cm";
        if (f.Modelo == "I" && SufixoI.Match(t.NomeAtual) is { Success: true } m)     // D1: mantém _MS/_BA (I15)
        {
            double? v = m.Groups[1].Value == "MS" ? t.P(MesaSupAltura) : t.P(MesaSupLargura);
            nome += v is double x ? $"_{m.Groups[1].Value}{Fmt(x)}cm" : m.Value;
        }
        return (nome + sufMarca, null);
    }

    /// <summary>
    /// Avalia todas as linhas: nome novo, erro, se muda, e conflitos de nome (D5) — dois tipos da mesma família (ou dois pisos)
    /// com o mesmo nome novo, ou nome novo igual ao de um tipo NÃO usado da família (<paramref name="nomesOcupados"/>,
    /// por família) → erro. Marca repetida em tipos diferentes → aviso.
    /// </summary>
    public static List<LinhaRenumerar> Avaliar(IReadOnlyList<(TipoLido Tipo, string Marca)> entradas,
                                               IReadOnlyDictionary<string, IReadOnlyCollection<string>>? nomesOcupados = null)
    {
        var calc = entradas.Select(e => (e.Tipo, Marca: (e.Marca ?? "").Trim(), R: Nome(e.Tipo, e.Marca ?? ""))).ToList();
        var porNome = calc.Where(c => c.R.Nome is not null).GroupBy(c => (c.Tipo.Familia, c.R.Nome!))
                          .ToDictionary(g => g.Key, g => g.Count());
        var porMarca = calc.Where(c => c.Marca.Length > 0).GroupBy(c => (Grupo(c.Tipo.Categoria), c.Marca))
                           .ToDictionary(g => g.Key, g => g.Select(x => x.Tipo.NomeAtual).ToList());
        var saida = new List<LinhaRenumerar>();
        foreach (var (t, marca, (nome, erro0)) in calc)
        {
            string? erro = erro0;
            var avisos = new List<string>();
            if (erro is null && nome!.IndexOfAny(CaracteresProibidos) >= 0)
                erro = $"nome {nome} tem caractere não aceito pelo Revit ({string.Join(" ", nome.Where(c => CaracteresProibidos.Contains(c)).Distinct())}) — corrija a marca";
            else if (erro is null && porNome[(t.Familia, nome!)] > 1)
                erro = $"nome {nome} repetido em {porNome[(t.Familia, nome!)]} tipos — mude a marca de um deles";
            else if (erro is null && nome != t.NomeAtual && nomesOcupados is not null &&
                     nomesOcupados.TryGetValue(t.Familia, out var ocup) && ocup.Contains(nome!))
                erro = $"já existe um tipo {nome} (sem peças) nesta família — apague-o ou mude a marca";
            if (marca.Length == 0 && t.Categoria != CategoriaElemento.Laje) avisos.Add("sem Marca de tipo");
            if (marca.Length > 0 && porMarca[(Grupo(t.Categoria), marca)] is { Count: > 1 } outros)
                avisos.Add($"marca {marca} também em {string.Join(", ", outros.Where(o => o != t.NomeAtual))}");
            saida.Add(new LinhaRenumerar(t, marca, erro is null ? nome : null, erro, erro is null && nome != t.NomeAtual, avisos));
        }
        return saida;
    }

    private static string Grupo(CategoriaElemento c) => c switch { CategoriaElemento.Viga => "V", CategoriaElemento.Pilar => "P", _ => "LA" };

    /// <summary>Prefixo da marca automática (D3).</summary>
    public static string Prefixo(CategoriaElemento c) => Grupo(c);

    private static int OrdemModelo(string m) => m switch { "L" => 0, "T" => 1, "I" => 2, "R" => 3, "J" => 4, "U" => 5, "R+PL" => 6, _ => 7 };

    /// <summary>
    /// Marca automática (D3/D4): V (todas as vigas), P (pilares), LA (lajes), 2 dígitos. <paramref name="soVazias"/> = só
    /// preenche as vazias com os próximos números livres do prefixo; senão renumera tudo do 01. Ordem: vigas por modelo
    /// L→T→I→R, h, largura; pilares por largura, h; lajes por espessura, sobrecarga; empate pelo nome atual.
    /// Devolve tipo (Id) → marca nova (só para os que mudam).
    /// </summary>
    public static Dictionary<long, string> MarcasAutomaticas(IReadOnlyList<(TipoLido Tipo, string Marca)> linhas, bool soVazias)
    {
        var novo = new Dictionary<long, string>();
        foreach (var grupo in linhas.GroupBy(l => l.Tipo.Categoria))
        {
            string pre = Prefixo(grupo.Key);
            var re = new Regex($"^{pre}(\\d+)$", RegexOptions.IgnoreCase);
            var ordenadas = grupo.OrderBy(l => OrdemModelo(l.Tipo.Modelo))
                                 .ThenBy(l => grupo.Key == CategoriaElemento.Laje ? l.Tipo.P(Espessura) ?? 0 : l.Tipo.P(SecaoAltura) ?? 0)
                                 .ThenBy(l => grupo.Key == CategoriaElemento.Laje ? l.Tipo.P(Sobrecarga) ?? 0 : LarguraDe(l.Tipo) ?? 0)
                                 .ThenBy(l => l.Tipo.NomeAtual, StringComparer.Ordinal).ToList();
            var usados = new HashSet<int>();
            if (soVazias)
                foreach (var l in grupo)
                    if (re.Match((l.Marca ?? "").Trim()) is { Success: true } m) usados.Add(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
            int n = 0;
            foreach (var l in ordenadas)
            {
                if (soVazias && (l.Marca ?? "").Trim().Length > 0) continue;
                do n++; while (usados.Contains(n));
                string marca = pre + n.ToString("00", CultureInfo.InvariantCulture);
                if (marca != (l.Marca ?? "").Trim()) novo[l.Tipo.Id] = marca;
            }
        }
        return novo;
    }

    private static double? LarguraDe(TipoLido t) =>
        Familias.FirstOrDefault(f => f.Nome == t.Familia) is { } f ? t.P(f.Largura) : null;
}
