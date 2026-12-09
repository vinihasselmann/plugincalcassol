using Cassol.Dimensionamento.Core.Vigas.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;

/// <summary>
/// Entradas de uma Marca de tipo da calha J (janela). Canal vem do modelo e é editável (RCL5). J1 (2026-12-09): lajes dos dois
/// lados (só carga, "0" = sem laje), capa das lajes e cargas distribuídas SC-G1/SC-G2/SC-Q (a reação das terças W entra por elas).
/// </summary>
public sealed record EntradasMarcaJ
{
    public string Marca { get; init; } = "";
    public bool SobrescreverObra { get; init; }
    public string Caa { get; init; } = "II";
    public double Fck { get; init; } = 50;
    public double Fckj { get; init; } = 35;
    public double FckCp { get; init; } = 40;
    public double VaoCm { get; init; }
    public string Uso { get; init; } = "comercial";
    // canal (K38:K40) e lado maior (K41)
    public double CanalTopo { get; init; }
    public double CanalFundo { get; init; }
    public double CanalProf { get; init; }
    /// <summary>Viga U (2026-12-09, canal editável como na J): largura do meio e profundidade da borda do degrau. Na U,
    /// <see cref="CanalFundo"/> é o fundo REAL do degrau; o trapézio equivalente é calculado em <see cref="EditorEntradasJ.Entrada"/>.</summary>
    public double CanalMeio { get; init; }
    public double CanalProfBorda { get; init; }
    // lajes apoiadas (C39:H39 esquerda, C41:H41 direita; vão em cm na janela) e capa das lajes (K43)
    public string LajeE { get; init; } = "0";
    public double VaoLajeECm { get; init; }
    public double RevE { get; init; }
    public double AcdE { get; init; }
    public string LajeD { get; init; } = "0";
    public double VaoLajeDCm { get; init; }
    public double RevD { get; init; }
    public double AcdD { get; init; }
    public double CapaLaje { get; init; } = 5;
    // cargas distribuídas (K44:K46, tf/m)
    public double ScG1 { get; init; }
    public double ScG2 { get; init; }
    public double ScQ { get; init; }
    /// <summary>Parede sobre a calha (C47 da planilha: esp. 0,20 m, 1200 kgf/m³) — desligada por padrão (QC6).</summary>
    public bool ParedeLigada { get; init; }
    public double HPar { get; init; }
    public CargaPontualJ[] Pontuais { get; init; } = { new(), new() };
}

/// <summary>Ponte GrupoVigaJ ↔ janela de entradas da J (sem WPF/Revit; testável).</summary>
public static class EditorEntradasJ
{
    public static readonly IReadOnlyList<string> Caas = new[] { "I", "II", "III", "IV" };
    public static IReadOnlyList<string> Usos => TabelasVPJ.Usos.Keys.ToList();
    public static IReadOnlyList<string> ModelosLaje => TabelasVPJ.Lajes.Keys.ToList();
    public const string SemLaje = "0";

    public static EntradasMarcaJ Inicial(GrupoVigaJ g, EntradasObra obra, PadroesProjeto padroes)
    {
        var b = g.EntradaBase ?? new EntradaVPJ();
        var s = g.Secao;
        return new EntradasMarcaJ
        {
            Marca = g.Rotulo, Caa = obra.Caa, Fck = obra.Fck, Fckj = obra.Fckj, FckCp = obra.FckCp,
            VaoCm = Math.Round((g.EntradaBase?.Vao ?? 0) * 100, 2), Uso = padroes.Base.Uso,
            CanalTopo = s?.CanalTopo ?? b.CanalTopo, CanalFundo = s?.CanalFundo ?? b.CanalFundo, CanalProf = s?.CanalProf ?? b.CanalProf,
            CanalMeio = g.EhU ? s?.LarguraMeio ?? 0 : 0, CanalProfBorda = g.EhU ? s?.ProfBorda ?? 0 : 0,
            LajeE = b.LajeE, VaoLajeECm = Math.Round(b.VaoLajeE * 100, 2), RevE = b.RevE, AcdE = b.AcdE,
            LajeD = b.LajeD, VaoLajeDCm = Math.Round(b.VaoLajeD * 100, 2), RevD = b.RevD, AcdD = b.AcdD,
            CapaLaje = b.CapaLaje, ScG1 = b.ScG1, ScG2 = b.ScG2, ScQ = b.ScQ,
        };
    }

    public static List<string> Validar(EntradasObra obra, EntradasMarcaJ m, GrupoVigaJ? g = null)
    {
        var e = new List<string>();
        string caa = m.SobrescreverObra ? m.Caa : obra.Caa;
        double fck = m.SobrescreverObra ? m.Fck : obra.Fck, fckj = m.SobrescreverObra ? m.Fckj : obra.Fckj,
               fckCp = m.SobrescreverObra ? m.FckCp : obra.FckCp;
        if (!Caas.Contains(caa)) e.Add($"CAA \"{caa}\" inválida (I a IV)");
        if (fck <= 0 || fckj <= 0 || fckCp <= 0) e.Add("fck, fckj e fck da capa precisam ser > 0");
        if (fckj > fck) e.Add($"fckj {F(fckj)} > fck {F(fck)}");
        if (m.VaoCm <= 0) e.Add("informe o vão de cálculo");
        if (!TabelasVPJ.Usos.ContainsKey(m.Uso)) e.Add($"uso \"{m.Uso}\" inválido");
        if (m.CanalTopo <= 0 || m.CanalFundo <= 0 || m.CanalProf <= 0) e.Add("canal: larguras e profundidade precisam ser > 0");
        if (g?.EhU == true)
        {
            if (m.CanalMeio <= 0 || m.CanalProfBorda <= 0) e.Add("viga U: largura do meio e profundidade da borda precisam ser > 0");
            else if (m.CanalProfBorda >= m.CanalProf) e.Add($"viga U: profundidade da borda {F(m.CanalProfBorda)} ≥ profundidade do canal {F(m.CanalProf)}");
            else if (m.CanalProf > 0 && PadroesVPJ.CanalEquivalenteU(m.CanalTopo, m.CanalMeio, m.CanalFundo, m.CanalProf, m.CanalProfBorda).FundoEq <= 0)
                e.Add("viga U: canal em degrau sem trapézio equivalente (fundo equivalente ≤ 0) — confira as larguras");
        }
        if (g?.Secao is { Bw: double bw } && m.CanalTopo >= bw) e.Add($"canal: largura do topo {F(m.CanalTopo)} ≥ largura da calha {F(bw)}");
        if (g?.Secao is { HMenor: double h } && m.CanalProf >= h) e.Add($"canal: profundidade {F(m.CanalProf)} ≥ lado menor {F(h)}");
        foreach (var (lado, mod, vao, rev, acd) in new[] { ("esquerda", m.LajeE, m.VaoLajeECm, m.RevE, m.AcdE),
                                                           ("direita", m.LajeD, m.VaoLajeDCm, m.RevD, m.AcdD) })
        {
            if (!TabelasVPJ.Lajes.ContainsKey(mod)) e.Add($"laje {lado}: modelo \"{mod}\" inválido (LPxx, ou 0 = sem laje)");
            if (vao < 0 || rev < 0 || acd < 0) e.Add($"laje {lado}: vão, revestimento e acidental não podem ser negativos");
        }
        if (m.CapaLaje < 0) e.Add("capa das lajes negativa");
        if (m.ScG1 < 0 || m.ScG2 < 0 || m.ScQ < 0) e.Add("cargas distribuídas SC-G1/SC-G2/SC-Q negativas");
        if (m.ParedeLigada && m.HPar <= 0) e.Add("parede ligada: informe a altura da parede (m)");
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

    public static EntradaVPJ Entrada(EntradaVPJ baseE, EntradasObra obra, EntradasMarcaJ m, bool ehU = false)
    {
        double fundo = ehU ? PadroesVPJ.CanalEquivalenteU(m.CanalTopo, m.CanalMeio, m.CanalFundo, m.CanalProf, m.CanalProfBorda).FundoEq : m.CanalFundo;
        var o = m.SobrescreverObra ? new EntradasObra { Caa = m.Caa, Fck = m.Fck, Fckj = m.Fckj, FckCp = m.FckCp } : obra;
        return baseE with
        {
            Caa = o.Caa, Fck = o.Fck, Fckj = o.Fckj, FckCp = o.FckCp, Vao = m.VaoCm / 100.0, Uso = m.Uso,
            CanalTopo = m.CanalTopo, CanalFundo = fundo, CanalProf = m.CanalProf,
            LajeE = m.LajeE, VaoLajeE = m.VaoLajeECm / 100.0, RevE = m.RevE, AcdE = m.AcdE,
            LajeD = m.LajeD, VaoLajeD = m.VaoLajeDCm / 100.0, RevD = m.RevD, AcdD = m.AcdD,
            CapaLaje = m.CapaLaje, ScG1 = m.ScG1, ScG2 = m.ScG2, ScQ = m.ScQ,
            HPar = m.ParedeLigada ? m.HPar : 0,
            Pontuais = new[] { m.Pontuais.Length > 0 ? m.Pontuais[0] with { } : new(), m.Pontuais.Length > 1 ? m.Pontuais[1] with { } : new() },
        };
    }

    /// <summary>Grupo com as entradas aplicadas. Lança se <see cref="Validar"/> falha.</summary>
    public static GrupoVigaJ Aplicar(GrupoVigaJ g, EntradasObra obra, EntradasMarcaJ m)
    {
        if (g.EntradaBase is null) throw new InvalidOperationException($"{g.Rotulo}: seção incompleta no modelo");
        var erros = Validar(obra, m, g);
        if (erros.Count > 0) throw new ArgumentException($"{g.Rotulo}: {string.Join("; ", erros)}");
        return new GrupoVigaJ
        {
            Marca = g.Marca, Instancias = g.Instancias, Histograma = g.Histograma, VaoCm = m.VaoCm, Secao = g.Secao,
            EntradaBase = Entrada(g.EntradaBase, obra, m, g.EhU), Cobertura = g.Cobertura, Avisos = g.Avisos,
            CanalU = g.EhU ? new CanalDegrauU(m.CanalMeio, m.CanalFundo, m.CanalProfBorda) : null,
        };
    }
}
