using System.Globalization;
using System.Text;

namespace Cassol.Dimensionamento.Core.Pilares.Escrita;

// PI6c (docs/21) — o que gravar no modelo depois de dimensionar um pórtico. Sem Revit (testável).
// Regras (RP7/RP8 + decisões da PI6c, docs/21 §PI6c):
//  - TAXA-CA fica no TIPO do pilar (CASSOL-PREO-Pilar-R / R+PL) → os pilares do pórtico são agrupados pelo tipo atual e, dentro
//    dele, pela seção final (em termos do modelo: SEÇÃO-Largura × SEÇÃO-Altura); TAXA-CA do grupo = a MAIOR dos pilares dele;
//  - seção igual à do tipo → só a TAXA-CA no tipo atual; seção diferente → tipo novo "R-{Largura}x{Altura}cm[ Ø{d}mm]-{marca}"
//    (padrão do Renumerar, D2/D11), criado duplicando o atual (ou reaproveitado, se já existe), mesma Marca de tipo; só os
//    pilares DESTE pórtico trocam de tipo;
//  - o tipo de destino tem peças fora deste pórtico (não verificadas agora) → a TAXA-CA NÃO diminui: grava max(atual, calculada),
//    com aviso (rodar os outros pórticos);
//  - só pilares que PASSAM; seção/arranjo MANUAL que não passa = gravado com aviso (AM1); automático que não passa / não arma =
//    fora, com aviso.

/// <summary>Um pilar do pórtico dimensionado, com o necessário para gravar.</summary>
public sealed record PilarGravar
{
    public long Id { get; init; }
    public string Nome { get; init; } = "";            // nome na janela (P02#1)
    public string Familia { get; init; } = "";
    public string TipoAtual { get; init; } = "";
    public string Marca { get; init; } = "";
    public double LarguraCm { get; init; }             // SEÇÃO-Largura atual
    public double AlturaCm { get; init; }              // SEÇÃO-Altura atual
    public bool LarguraNoPlano { get; init; }          // Largura = h (no plano do pórtico)
    public double? CondutorMm { get; init; }           // R+PL: CONDUTOR PLUVIAL-Diâmetro (mm) — entra no nome
    /// <summary>Seção final (b fora × h no plano, cm); null = não dimensionado.</summary>
    public double? BFinalCm { get; init; }
    public double? HFinalCm { get; init; }
    public double? Taxa { get; init; }                 // TAXA-CA calculada (kg/m³, já MROUND de 10)
    public bool Passa { get; init; }
    public bool Manual { get; init; }

    /// <summary>Seção final em termos do modelo (Largura, Altura).</summary>
    public (double Largura, double Altura)? SecaoModelo => BFinalCm is double b && HFinalCm is double h
        ? (LarguraNoPlano ? (h, b) : (b, h)) : null;
}

/// <summary>Estado de um tipo no modelo (antes de gravar).</summary>
public sealed record TipoPilarModelo(int Instancias, double? TaxaCA);

/// <summary>Uma alteração = um tipo de destino no modelo.</summary>
public sealed record AlteracaoPilar
{
    public string Familia { get; init; } = "";
    public string Marca { get; init; } = "";
    public string TipoAtual { get; init; } = "";
    public string TipoDestino { get; init; } = "";
    public bool TrocaSecao { get; init; }
    public double LarguraCm { get; init; }
    public double AlturaCm { get; init; }
    public string SecaoAntes { get; init; } = "";      // "50x60" (Largura x Altura)
    public string SecaoDepois { get; init; } = "";
    public IReadOnlyList<long> Instancias { get; init; } = Array.Empty<long>();
    public IReadOnlyList<string> Pilares { get; init; } = Array.Empty<string>();
    public double TaxaCalculada { get; init; }         // maior dos pilares do grupo
    public double? TaxaAntes { get; init; }            // a do tipo de destino, se já existe
    public double TaxaCA { get; init; }                // gravada
    public bool Manual { get; init; }
    public bool NaoPassa { get; init; }                // manual gravado sem passar (AM1)
    public List<string> Avisos { get; init; } = new();
}

public sealed class PlanoPilares
{
    public List<AlteracaoPilar> Alteracoes { get; } = new();
    /// <summary>Pilares que ficam de fora (não passam / não armam), com o motivo.</summary>
    public List<string> Fora { get; } = new();
}

public static class PlanoGravacaoPilares
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string G(double v) => Math.Round(v, 2).ToString("0.##", Inv);

    /// <summary>"R-50x60cm-P02" / "R-50x50cm Ø150mm-P02" (Renumerar D2/D11).</summary>
    public static string NomeTipo(double largura, double altura, string marca, double? condutorMm = null) =>
        $"R-{G(largura)}x{G(altura)}cm" + (condutorMm is double d && d > 0 ? $" Ø{G(d)}mm" : "") +
        (string.IsNullOrWhiteSpace(marca) ? "" : $"-{marca.Trim()}");

    public static string Secao(double largura, double altura) => $"{G(largura)}x{G(altura)}";

    /// <param name="tipos">estado dos tipos da família no modelo, por "família|tipo".</param>
    public static PlanoPilares Montar(IEnumerable<PilarGravar> pilares, IReadOnlyDictionary<string, TipoPilarModelo> tipos)
    {
        var plano = new PlanoPilares();
        var validos = new List<PilarGravar>();
        foreach (var p in pilares)
        {
            if (p.SecaoModelo is null || p.Taxa is null) { plano.Fora.Add($"{p.Nome}: sem resultado (não dimensionado ou não arma) — não gravado"); continue; }
            if (!p.Passa && !p.Manual) { plano.Fora.Add($"{p.Nome}: NÃO PASSA — não gravado"); continue; }
            validos.Add(p);
        }

        // agrupa por tipo atual e seção final (modelo)
        foreach (var g in validos.GroupBy(p => (p.Familia, p.TipoAtual, p.SecaoModelo!.Value.Largura, p.SecaoModelo!.Value.Altura))
                                  .OrderBy(g => g.Key.TipoAtual, StringComparer.Ordinal).ThenBy(g => g.Key.Largura * g.Key.Altura))
        {
            var lista = g.ToList();
            var p0 = lista[0];
            string marca = p0.Marca;
            bool troca = Math.Abs(g.Key.Largura - p0.LarguraCm) > 0.01 || Math.Abs(g.Key.Altura - p0.AlturaCm) > 0.01;
            string destino = troca ? NomeTipo(g.Key.Largura, g.Key.Altura, marca, p0.CondutorMm) : p0.TipoAtual;
            double calc = lista.Max(p => p.Taxa!.Value);
            // dois grupos do pórtico no mesmo tipo de destino (ex.: um fica, outro vem de outro tipo com a mesma seção/marca):
            // a TAXA-CA do tipo é a maior entre eles
            double calcTipo = validos.Where(p => p.Familia == g.Key.Familia && Destino(p) == destino).Max(p => p.Taxa!.Value);
            if (calcTipo > calc) calc = calcTipo;
            var av = new List<string>();

            tipos.TryGetValue(Chave(g.Key.Familia, destino), out var est);
            double? antes = est?.TaxaCA;
            // peças do tipo de destino fora deste grupo (não verificadas agora)
            // (os deste pórtico que estão no tipo de destino ou ficam nele — lista — ou saem para outra seção)
            int fora = (est?.Instancias ?? 0) -
                       validos.Count(p => p.Familia == g.Key.Familia && p.TipoAtual == destino);
            if (troca && est is not null) av.Add($"tipo {destino} já existe — reaproveitado (seção conferida/ajustada)");
            double gravar = calc;
            if (fora > 0 && antes is double a && a > calc)
            {
                gravar = a;
                av.Add($"o tipo {destino} tem {fora} peça(s) fora deste pórtico com TAXA-CA {G(a)} > {G(calc)} — mantida a maior " +
                       "(rode os outros pórticos)");
            }
            else if (fora > 0)
                av.Add($"o tipo {destino} tem {fora} peça(s) fora deste pórtico (não verificadas agora) — recebem a mesma TAXA-CA");
            if (troca)
            {
                int ficam = (tipos.TryGetValue(Chave(g.Key.Familia, p0.TipoAtual), out var eA) ? eA.Instancias : 0) -
                            validos.Count(p => p.Familia == g.Key.Familia && p.TipoAtual == p0.TipoAtual &&
                                               (Math.Abs(p.SecaoModelo!.Value.Largura - p0.LarguraCm) > 0.01 ||
                                                Math.Abs(p.SecaoModelo!.Value.Altura - p0.AlturaCm) > 0.01));
                if (ficam > 0)
                    av.Add($"{ficam} peça(s) continuam no tipo {p0.TipoAtual} (mesma Marca de tipo {marca}) — renumerar depois se for o caso");
            }
            if (lista.Select(p => p.Taxa).Distinct().Count() > 1)
                av.Add($"TAXA-CA dos pilares: {string.Join(", ", lista.Select(p => $"{p.Nome} {G(p.Taxa!.Value)}"))} — gravada a maior");
            bool naoPassa = lista.Any(p => !p.Passa);
            if (naoPassa) av.Add($"MANUAL que NÃO PASSA: {string.Join(", ", lista.Where(p => !p.Passa).Select(p => p.Nome))}");

            plano.Alteracoes.Add(new AlteracaoPilar
            {
                Familia = g.Key.Familia, Marca = marca, TipoAtual = p0.TipoAtual, TipoDestino = destino, TrocaSecao = troca,
                LarguraCm = g.Key.Largura, AlturaCm = g.Key.Altura,
                SecaoAntes = Secao(p0.LarguraCm, p0.AlturaCm), SecaoDepois = Secao(g.Key.Largura, g.Key.Altura),
                Instancias = lista.Select(p => p.Id).ToList(), Pilares = lista.Select(p => p.Nome).ToList(),
                TaxaCalculada = calc, TaxaAntes = antes, TaxaCA = gravar,
                Manual = lista.Any(p => p.Manual), NaoPassa = naoPassa, Avisos = av,
            });
        }
        return plano;
    }

    public static string Chave(string familia, string tipo) => familia + "|" + tipo;

    /// <summary>Nome do tipo de destino de um pilar (o atual, se a seção não muda).</summary>
    public static string Destino(PilarGravar p)
    {
        var (l, a) = p.SecaoModelo!.Value;
        bool troca = Math.Abs(l - p.LarguraCm) > 0.01 || Math.Abs(a - p.AlturaCm) > 0.01;
        return troca ? NomeTipo(l, a, p.Marca, p.CondutorMm) : p.TipoAtual;
    }

    // ------------------------------------------------------------------ log CSV
    public const string CabecalhoCsv =
        "data;portico;marca;pilares;ids;tipo_antes;tipo_depois;tipo_criado;secao_antes;secao_depois;" +
        "taxa_ca_antes;taxa_ca_depois;taxa_ca_calculada;origem;avisos";

    private static string Csv(string s) =>
        s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    private static string N(double? v) => v is double d ? d.ToString("0.###", Inv) : "";

    public static string LinhaCsv(DateTime quando, string portico, AlteracaoPilar a, bool criado, IEnumerable<string> avisos) =>
        string.Join(";", new[]
        {
            quando.ToString("yyyy-MM-dd HH:mm:ss", Inv), Csv(portico), Csv(a.Marca), Csv(string.Join(" ", a.Pilares)),
            string.Join(" ", a.Instancias), Csv(a.TipoAtual), Csv(a.TipoDestino), criado ? "sim" : "não",
            a.SecaoAntes, a.SecaoDepois, N(a.TaxaAntes), N(a.TaxaCA), N(a.TaxaCalculada),
            a.NaoPassa ? "MANUAL — NÃO PASSA" : a.Manual ? "MANUAL" : "automático",
            Csv(string.Join(" | ", a.Avisos.Concat(avisos))),
        });

    /// <summary>Acrescenta ao log (cria com cabeçalho; UTF-8 com BOM para o Excel).</summary>
    public static void AcrescentarLog(string caminho, IEnumerable<string> linhas)
    {
        bool novo = !File.Exists(caminho);
        var sb = new StringBuilder();
        if (novo) sb.AppendLine(CabecalhoCsv);
        foreach (var l in linhas) sb.AppendLine(l);
        File.AppendAllText(caminho, sb.ToString(), new UTF8Encoding(novo));
    }
}
