using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Persistencia;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Leitura;
using Cassol.Dimensionamento.Core.Pilares.PCalc;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>
/// PI6b: o pórtico lido do modelo (PI6a) + cargas (PI4b) prontos para dimensionar fora da API do Revit (em segundo plano):
/// pórtico → P-Calc → seção (RP14–RP16), com as seções manuais forçadas (AM-P1).
/// </summary>
public sealed class PorticoPilares
{
    public LeituraPortico Leitura { get; }
    public List<FzPilar> Fz { get; }
    public double Faixa { get; }
    public string Descricao { get; }
    public List<string> Avisos { get; }

    public PorticoPilares(LeituraPortico leitura, List<FzPilar> fz, double faixa, string descricao, List<string> avisos)
    {
        Leitura = leitura; Fz = fz; Faixa = faixa; Descricao = descricao; Avisos = avisos;
    }

    public bool Calculavel => Leitura.Pilares.All(p => p.AlturaLivreCm is > 0);

    public ResultadoDimPortico Dimensionar(LimitesPilares limites, IReadOnlyList<SecaoPilar?> forcadas, Action<string>? progresso,
                                           CancellationToken cancelar)
    {
        var r = Leitura;
        return OtimizadorPilar.DimensionarPortico(r.ParaPortico(Faixa), r.Pilares.Select(p => p.Secao).ToList(),
            r.Pilares.Select(p => (RegraSecoes?)limites.Aplicar(p.Regra())).ToList(),
            (k, s) => { var f = CargasPilar.ComSecao(Fz[k], r.Pilares[k], s); return (f.FzMax, f.FzMin); },
            (k, s) => Fz[k].MomentoTopo, paralelo: Math.Max(1, Environment.ProcessorCount), cancelar: cancelar,
            progresso: progresso, forcadas: forcadas);
    }

    /// <summary>Altura do tramo do pilar k (m) — a do P-Calc (l = altura livre, PC7).</summary>
    public double AlturaM(int k) => (Leitura.Pilares[k].AlturaLivreCm ?? 0) / 100.0;
}

/// <summary>Uma linha da janela do pórtico (um pilar).</summary>
public sealed class LinhaPilar : Observavel
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private static string F(double? v, string f = "0.##") => v is double d && double.IsFinite(d) ? d.ToString(f, Br) : "—";

    public int K { get; init; }
    public PilarNoPortico Pilar { get; init; } = null!;
    public string Nome => Pilar.Nome;
    public string Modelo => Pilar.Secao.Nome;
    public long Id => Pilar.Pilar.Id;

    /// <summary>AM-P1: seção escolhida pelo projetista (null = automática).</summary>
    public SecaoPilar? SecaoManual { get; set; }
    /// <summary>RP9 / AM-P2: arranjo escolhido no P-Calc (null = o automático de menor custo).</summary>
    public List<double[]>? BarrasManual { get; set; }
    /// <summary>Seção para a qual o arranjo manual foi feito (as coordenadas dependem dela).</summary>
    public string? BarrasSecao { get; set; }
    /// <summary>Configuração do P-Calc usada no arranjo manual (null = padrão Cassol).</summary>
    public ConfigPCalc? ConfigManual { get; set; }

    public ResultadoPilar? Resultado { get; private set; }
    public (double FzMax, double FzMin)? FzAtual { get; private set; }
    public (double MTopo, double MBase)? M { get; private set; }
    /// <summary>Verificação do arranjo manual nos esforços atuais.</summary>
    public DadosPCalc? VerifManual { get; private set; }
    public string Erro { get; private set; } = "";

    public SecaoPilar? SecaoFinal => SecaoManual ?? Resultado?.Final?.Secao;
    public bool Manual => SecaoManual is not null || BarrasManual is not null;
    public string Secao => SecaoFinal?.Nome ?? (Resultado is null ? "" : "—");
    public string Origem => SecaoManual is not null && BarrasManual is not null ? "MANUAL (seção + arranjo)"
        : SecaoManual is not null ? "MANUAL (seção)" : BarrasManual is not null ? "MANUAL (arranjo)" : Resultado is null ? "" : "automático";
    public string FzTexto => FzAtual is { } f ? $"{F(f.FzMax, "0.0")} / {F(f.FzMin, "0.0")}" : "";
    public string MBase => F(M?.MBase, "0.00");

    private List<double[]>? BarrasFinais => VerifManual?.Barras ?? Resultado?.Final?.Barras;
    private double? AreaAs => BarrasFinais?.Sum(b => b[2]);
    public string Arranjo
    {
        get
        {
            var b = BarrasFinais;
            if (b is null || b.Count == 0) return Resultado is null ? "" : "não arma";
            var fis = b.Select(x => x[3]).Distinct().ToList();
            return $"{b.Count} Ø{string.Join("/", fis.Select(f => F(f * 10, "0.#")))}";
        }
    }
    public double? Rho => SecaoFinal is { } s && AreaAs is double a ? a / (s.Area * 1e4) : null;
    public string RhoTexto => F(Rho * 100, "0.00");
    public double? Taxa => Rho is double r ? LevantamentoPilar.TaxaCA(r) : null;
    public string TaxaTexto => F(Taxa, "0");
    public double? Fs => VerifManual?.Resultados.FsMin ?? Resultado?.Final?.FsMin;
    public string FsTexto => F(Fs, "0.00");
    public bool Passa => Erro.Length == 0 && Fs is >= 1.0 && BarrasFinais is { Count: > 0 } &&
                         (VerifManual is null || Enumerable.Range(0, VerifManual.Esforcos.Count).All(i =>
                             string.IsNullOrEmpty(VerifManual.Erros.Nrd[i]) && string.IsNullOrEmpty(VerifManual.Erros.Ord2[i]) &&
                             string.IsNullOrEmpty(VerifManual.Erros.Ord2MMin[i])));
    public string Status => Erro.Length > 0 ? "ERRO" : Resultado is null ? "—" : Passa ? "PASSA" : "NÃO PASSA";
    public List<string> AvisosManuais { get; } = new();
    public string AvisoCurto => Erro.Length > 0 ? Erro
        : string.Join(" · ", (Resultado?.Avisos ?? new()).Concat(AvisosManuais).Concat(Pilar.Avisos).Take(3));

    public void Definir(ResultadoPilar? r, (double, double)? fz, (double, double)? m, string erro = "")
    {
        Resultado = r; FzAtual = fz; M = m; Erro = erro;
        VerifManual = null;
        Avisar(string.Empty);
    }

    public void DefinirVerificacao(DadosPCalc? v)
    {
        VerifManual = v;
        Avisar(string.Empty);
    }

    public void Atualizar() => Avisar(string.Empty);

    // ------------------------------------------------------------------ AM-P2: gravado no projeto (Extensible Storage do P1)
    public const string GrupoSalvo = "pilar:manual";

    public JsonObject? ParaJson()
    {
        if (!Manual) return null;
        var o = new JsonObject();
        if (SecaoManual is { } s) o["Secao"] = s.Nome;
        if (BarrasSecao is { } bs) o["BarrasSecao"] = bs;
        if (BarrasManual is { } b) o["Barras"] = new JsonArray(b.Select(x => (JsonNode?)new JsonArray(x.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray())).ToArray());
        return o;
    }

    /// <summary>Lê a escolha salva; "" se ok, ou o aviso.</summary>
    public string Restaurar(JsonObject o)
    {
        try
        {
            if (o["Secao"]?.GetValue<string>() is { } nome)
            {
                var p = nome.Split('x');
                SecaoManual = OtimizadorPilar.Secao(int.Parse(p[0], CultureInfo.InvariantCulture), int.Parse(p[1], CultureInfo.InvariantCulture));
            }
            if (o["Barras"] is JsonArray arr)
                BarrasManual = arr.Select(x => x!.AsArray().Select(v => v!.GetValue<double>()).ToArray()).ToList();
            BarrasSecao = o["BarrasSecao"]?.GetValue<string>();
            if (BarrasManual is not null && BarrasSecao is null) BarrasManual = null;
            return "";
        }
        catch (Exception ex) { SecaoManual = null; BarrasManual = null; BarrasSecao = null; return $"{Nome}: escolha manual salva ilegível ({ex.Message}) — ignorada"; }
    }

    public string Detalhe(PorticoPilares portico, ResultadoPorticoCassol? rp)
    {
        var sb = new StringBuilder();
        var p = Pilar;
        sb.AppendLine($"{Nome} — id {Id} — {p.Pilar.Familia} : {p.Pilar.Tipo} — {Status} — {Origem}");
        sb.AppendLine($"   seção do modelo {Modelo} (b fora × h no plano) · altura livre {F(p.AlturaLivreCm, "0.#")} cm ({p.OrigemAltura})" +
                      $" · vigas apoiadas: {(p.Vigas.Count == 0 ? "nenhuma" : string.Join("; ", p.Vigas.Select(v => $"{v.Marca} (bw {F(v.BwCm, "0.#")})")))}");
        if (SecaoFinal is { } s)
        {
            var fz = CargasPilar.ComSecao(portico.Fz[K], p, s);
            sb.AppendLine($"   CARGAS (seção {s.Nome}): peso próprio {F(fz.PesoProprio, "0.###")} · permanente {F(fz.Permanente, "0.###")} · " +
                          $"acidental {F(fz.Acidental, "0.###")} · sucção {F(fz.Succao, "0.###")} → Fz máx {F(fz.FzMax, "0.###")} · Fz mín {F(fz.FzMin, "0.###")} tf");
            foreach (var c in fz.Cargas)
                sb.AppendLine($"      {c.Origem}: G1 {F(c.G1, "0.###")} · G2 {F(c.G2, "0.###")} · Q {F(c.Q, "0.###")}" + (c.ExcentricidadeM != 0 ? $" · e {F(c.ExcentricidadeM, "0.###")} m" : ""));
        }
        if (rp is not null)
            foreach (var caso in rp.Casos)
                sb.AppendLine($"   {caso.Key}: M base {F(caso.Value[K].MBase, "0.###")} · M topo {F(caso.Value[K].MTopo, "0.###")} tf·m");
        if (Resultado is { } r)
        {
            sb.AppendLine($"   P-Calc — esforços: {string.Join(" | ", r.Esforcos.Select(x => string.Join("; ", x.Select(v => F(v, "0.##")))))} (N; Mx topo; My topo; Mx base; My base)");
            foreach (var t in r.Tentativas)
                sb.AppendLine($"      {t.Secao.Nome}: {(t.Arma ? "ARMA" : "não")}" +
                              (t.NBarras > 0 ? $" — {t.NBarras} Ø{F(t.Fi * 10, "0.#")} (As {F(t.AreaAs, "0.00")} cm², ρ {F(t.Rho * 100, "0.00")} %, TAXA {F(t.Taxa, "0")}, FS {F(t.FsMin, "0.00")})" : "") +
                              (t.Motivo.Length > 0 ? $" — {t.Motivo}" : ""));
        }
        if (VerifManual is { } v)
            sb.AppendLine($"   ARRANJO MANUAL: {v.Barras.Count} barras, As {F(v.Barras.Sum(b => b[2]), "0.00")} cm², FS {F(v.Resultados.FsMin, "0.00")}");
        sb.AppendLine($"   RESULTADO: {Secao} {Arranjo} · ρ {RhoTexto} % · TAXA-CA {TaxaTexto} kg/m³ · FS {FsTexto}");
        foreach (var a in (Resultado?.Avisos ?? new()).Concat(AvisosManuais).Concat(p.Avisos)) sb.AppendLine($"   ! {a}");
        if (Erro.Length > 0) sb.AppendLine($"   ! {Erro}");
        return sb.ToString();
    }
}
