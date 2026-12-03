using Cassol.Dimensionamento.Core.Vigas.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;

/// <summary>
/// Entradas de uma Marca de tipo da R (janela). Vigas R são de fechamento (usuário, 2026-12-03): as caixas
/// <see cref="LajeLigada"/> e <see cref="ParedeLigada"/> vêm DESLIGADAS; a parede é digitada (ex.: 2,60 m).
/// </summary>
public sealed record EntradasMarcaR
{
    public string Marca { get; init; } = "";
    public bool SobrescreverObra { get; init; }
    public string Caa { get; init; } = "II";
    public double Fck { get; init; } = 50;
    public double Fckj { get; init; } = 35;
    public double FckCp { get; init; } = 40;
    public double VaoCm { get; init; }
    public string Uso { get; init; } = "residencial";
    /// <summary>Parede sobre a viga (C47 da planilha da L: esp. 0,20 m, 1200 kgf/m³).</summary>
    public bool ParedeLigada { get; init; }
    public double HPar { get; init; }
    /// <summary>Laje apoiada (C39/H39/F39/G39 + capa C33) — pré-preenchida com a laje detectada, se houver.</summary>
    public bool LajeLigada { get; init; }
    public string Laje { get; init; } = "LP20";
    public double VaoLajeCm { get; init; }
    public double Rev { get; init; }
    public double Acd { get; init; }
    public double Capa { get; init; } = 5;
    /// <summary>Até 2 cargas pontuais (C44/C45 da planilha da L; x em m, G1/G2/Q em tf).</summary>
    public CargaPontualR[] Pontuais { get; init; } = { new(), new() };
}

/// <summary>Ponte GrupoVigaR ↔ janela de entradas da R (sem WPF/Revit; testável).</summary>
public static class EditorEntradasR
{
    public static readonly IReadOnlyList<string> Caas = new[] { "I", "II", "III", "IV" };
    public static IReadOnlyList<string> Usos => TabelasVPR.Usos.Keys.ToList();
    /// <summary>Modelos para a caixa Laje (sem o "0").</summary>
    public static IReadOnlyList<string> ModelosLaje => TabelasVPR.Lajes.Keys.Where(k => k != "0").ToList();

    public static EntradasMarcaR Inicial(GrupoVigaR g, EntradasObra obra, PadroesProjeto padroes)
    {
        var b = g.EntradaBase;
        var l = g.LajeDetectada;
        double rev = padroes.Rev, acd = padroes.Base.Acd;
        if (l?.SobrecargaTotal is double tot) acd = Math.Max(0, tot - rev);
        return new EntradasMarcaR
        {
            Marca = g.Rotulo, Caa = obra.Caa, Fck = obra.Fck, Fckj = obra.Fckj, FckCp = obra.FckCp,
            VaoCm = Math.Round((b?.Vao ?? 0) * 100, 2), Uso = padroes.Base.Uso,
            ParedeLigada = false, HPar = 0,
            LajeLigada = false, Laje = l?.Modelo ?? "LP20",
            VaoLajeCm = Math.Round(l?.VaoLajeCm ?? padroes.Base.VaoLaje * 100, 2), Rev = rev, Acd = acd,
            Capa = l?.CapaCm ?? padroes.CapaSeAusente,
        };
    }

    public static List<string> Validar(EntradasObra obra, EntradasMarcaR m)
    {
        var e = new List<string>();
        string caa = m.SobrescreverObra ? m.Caa : obra.Caa;
        double fck = m.SobrescreverObra ? m.Fck : obra.Fck, fckj = m.SobrescreverObra ? m.Fckj : obra.Fckj,
               fckCp = m.SobrescreverObra ? m.FckCp : obra.FckCp;
        if (!Caas.Contains(caa)) e.Add($"CAA \"{caa}\" inválida (I a IV)");
        if (fck <= 0 || fckj <= 0 || fckCp <= 0) e.Add("fck, fckj e fck da capa precisam ser > 0");
        if (fckj > fck) e.Add($"fckj {F(fckj)} > fck {F(fck)}");
        if (m.VaoCm <= 0) e.Add("informe o vão de cálculo");
        if (!TabelasVPR.Usos.ContainsKey(m.Uso)) e.Add($"uso \"{m.Uso}\" inválido");
        if (m.ParedeLigada && m.HPar <= 0) e.Add("parede ligada: informe a altura da parede (m), ex.: 2,60");
        if (m.LajeLigada)
        {
            if (!ModelosLaje.Contains(m.Laje)) e.Add($"laje \"{m.Laje}\" inválida (LP15…LP50)");
            if (m.VaoLajeCm <= 0) e.Add("laje ligada: informe o vão da laje");
            if (m.Rev < 0 || m.Acd < 0) e.Add("revestimento/acidental da laje negativo");
            if (m.Capa < 0) e.Add("capa negativa");
        }
        for (int i = 0; i < m.Pontuais.Length; i++)
        {
            var p = m.Pontuais[i];
            bool ativa = p.G1 != 0 || p.G2 != 0 || p.Q != 0;
            if (p.G1 < 0 || p.G2 < 0 || p.Q < 0) e.Add($"carga pontual {i + 1}: valores negativos");
            if (ativa && (p.X <= 0 || p.X >= m.VaoCm / 100.0))
                e.Add($"carga pontual {i + 1}: x = {F(p.X)} m fora do vão (0 < x < {F(m.VaoCm / 100.0)} m)");
        }
        return e;
    }

    /// <summary>Entrada de cálculo da marca (caixas desligadas → laje "0", capa 0, parede 0).</summary>
    public static EntradaVPR Entrada(EntradaVPR baseE, EntradasObra obra, EntradasMarcaR m)
    {
        var o = m.SobrescreverObra ? new EntradasObra { Caa = m.Caa, Fck = m.Fck, Fckj = m.Fckj, FckCp = m.FckCp } : obra;
        var e = baseE with
        {
            Caa = o.Caa, Fck = o.Fck, Fckj = o.Fckj, FckCp = o.FckCp, Vao = m.VaoCm / 100.0, Uso = m.Uso,
            HPar = m.ParedeLigada ? m.HPar : 0,
            Laje = "0", VaoLaje = 0, Rev = 0, Acd = 0, Capa = 0,
            Pontuais = new[] { m.Pontuais.Length > 0 ? m.Pontuais[0] with { } : new(), m.Pontuais.Length > 1 ? m.Pontuais[1] with { } : new() },
        };
        if (m.LajeLigada)
            e = e with { Laje = m.Laje, VaoLaje = m.VaoLajeCm / 100.0, Rev = m.Rev, Acd = m.Acd, Capa = m.Capa };
        return e;
    }

    /// <summary>Grupo com as entradas aplicadas. Lança se <see cref="Validar"/> falha.</summary>
    public static GrupoVigaR Aplicar(GrupoVigaR g, EntradasObra obra, EntradasMarcaR m)
    {
        if (g.EntradaBase is null) throw new InvalidOperationException($"{g.Rotulo}: seção incompleta no modelo");
        var erros = Validar(obra, m);
        if (erros.Count > 0) throw new ArgumentException($"{g.Rotulo}: {string.Join("; ", erros)}");
        return new GrupoVigaR
        {
            Marca = g.Marca, Instancias = g.Instancias, Histograma = g.Histograma, VaoCm = m.VaoCm, Secao = g.Secao,
            EntradaBase = Entrada(g.EntradaBase, obra, m), LajeDetectada = g.LajeDetectada, Avisos = g.Avisos,
        };
    }
}
