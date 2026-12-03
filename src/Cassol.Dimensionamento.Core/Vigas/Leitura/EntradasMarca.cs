using Cassol.Dimensionamento.Core.Vigas.VPL;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Vigas.Leitura;

/// <summary>Padrões da obra editados na janela de entradas (valem para todas as marcas sem sobrescrita).</summary>
public sealed record EntradasObra
{
    public string Caa { get; init; } = "II";
    public double Fck { get; init; } = 50;
    public double Fckj { get; init; } = 35;
    public double FckCp { get; init; } = 40;

    public static EntradasObra De(EntradaVPL e) => new() { Caa = e.Caa, Fck = e.Fck, Fckj = e.Fckj, FckCp = e.FckCp };
}

/// <summary>Laje de um cenário da marca, como editada na janela (vão em cm; cargas em kgf/m²).</summary>
public sealed record EntradasLaje
{
    public string Rotulo { get; init; } = "";
    /// <summary>LPxx. Só é editável na laje manual (marca sem laje detectada).</summary>
    public string Modelo { get; init; } = "LP20";
    public int NPecas { get; init; }
    public double Capa { get; init; } = 5;
    public bool Incompativel { get; init; }
    /// <summary>Laje informada à mão (o modelo não tinha laje LP apoiada).</summary>
    public bool Manual { get; init; }
    public double VaoLajeCm { get; init; }
    public double Rev { get; init; }
    public double Acd { get; init; }
    public string Uso { get; init; } = "comercial";
}

/// <summary>Entradas de uma Marca de tipo: sobrescrita dos padrões da obra, vão, cargas e lajes.</summary>
public sealed record EntradasMarca
{
    public string Marca { get; init; } = "";
    /// <summary>true → usa Caa/Fck/Fckj/FckCp abaixo em vez dos da obra.</summary>
    public bool SobrescreverObra { get; init; }
    public string Caa { get; init; } = "II";
    public double Fck { get; init; } = 50;
    public double Fckj { get; init; } = 35;
    public double FckCp { get; init; } = 40;
    /// <summary>Vão de cálculo (cm); pré-preenchido com a moda de PEÇA-Comprimento.</summary>
    public double VaoCm { get; init; }
    /// <summary>Altura da parede sobre a viga (m) — C47.</summary>
    public double HPar { get; init; }
    /// <summary>Largura colaborante da capa b.capa (C31, cm) — digitável por marca (M1, 2026-12-03); padrão da obra.</summary>
    public double BCapa { get; init; }
    /// <summary>Duas cargas pontuais (x em m; G1/G2/Q em tf). X = 0 e cargas 0 = sem carga.</summary>
    public CargaPontual[] Pontuais { get; init; } = { new(), new() };
    public IReadOnlyList<EntradasLaje> Lajes { get; init; } = Array.Empty<EntradasLaje>();
}

/// <summary>
/// Etapa 6 — ponte entre o GrupoViga lido do modelo e a janela de entradas: gera os valores iniciais
/// (modelo + padrões da obra), valida o que o projetista digitou e devolve o grupo com as entradas
/// aplicadas em todos os cenários de laje. Sem dependência de WPF/Revit (testável).
/// </summary>
public static class EditorEntradas
{
    public static readonly IReadOnlyList<string> Caas = new[] { "I", "II", "III", "IV" };
    public static IReadOnlyList<string> Usos => TabelasVPL.Usos.Keys.ToList();
    public static IReadOnlyList<string> ModelosLaje => TabelasVPL.Lajes.Keys.ToList();

    /// <summary>Valores iniciais da marca. Sem laje detectada → uma laje manual sem modelo (o projetista escolhe o LP).</summary>
    public static EntradasMarca Inicial(GrupoViga g, EntradasObra obra, PadroesProjeto padroes)
    {
        var b = g.EntradaBase ?? padroes.Base;
        var lajes = g.Cenarios.Select(c => new EntradasLaje
        {
            Rotulo = c.Laje.Rotulo, Modelo = c.Entrada.Laje, NPecas = c.NPecas, Capa = c.Entrada.Capa,
            Incompativel = c.Incompativel, VaoLajeCm = Math.Round(c.Entrada.VaoLaje * 100, 2),
            Rev = c.Entrada.Rev, Acd = c.Entrada.Acd, Uso = c.Entrada.Uso,
        }).ToList();
        if (lajes.Count == 0 && g.EntradaBase is not null)
            lajes.Add(new EntradasLaje
            {
                Rotulo = "(manual)", Modelo = "", NPecas = g.Instancias.Count, Capa = padroes.CapaSeAusente,
                Manual = true, VaoLajeCm = Math.Round(padroes.Base.VaoLaje * 100, 2), Rev = padroes.Rev,
                Acd = padroes.Base.Acd, Uso = padroes.Base.Uso,
            });
        return new EntradasMarca
        {
            Marca = g.Rotulo, Caa = obra.Caa, Fck = obra.Fck, Fckj = obra.Fckj, FckCp = obra.FckCp,
            VaoCm = Math.Round(b.Vao * 100, 2), HPar = b.HPar, BCapa = b.BCapa,
            Pontuais = new[] { Copia(b.Pontuais, 0), Copia(b.Pontuais, 1) },
            Lajes = lajes,
        };
    }

    private static CargaPontual Copia(CargaPontual[] p, int i) => i < p.Length ? p[i] with { } : new CargaPontual();

    /// <summary>Erros que impedem o dimensionamento (lista vazia = ok).</summary>
    public static List<string> Validar(EntradasObra obra, EntradasMarca m)
    {
        var e = new List<string>();
        string caa = m.SobrescreverObra ? m.Caa : obra.Caa;
        double fck = m.SobrescreverObra ? m.Fck : obra.Fck, fckj = m.SobrescreverObra ? m.Fckj : obra.Fckj,
               fckCp = m.SobrescreverObra ? m.FckCp : obra.FckCp;
        if (!Caas.Contains(caa)) e.Add($"CAA \"{caa}\" inválida (I a IV)");
        if (fck <= 0 || fckj <= 0 || fckCp <= 0) e.Add("fck, fckj e fck da capa precisam ser > 0");
        if (fckj > fck) e.Add($"fckj {F(fckj)} > fck {F(fck)}");
        if (m.VaoCm <= 0) e.Add("informe o vão de cálculo");
        if (m.HPar < 0) e.Add("altura de parede negativa");
        if (m.BCapa < 0) e.Add("b.capa negativo");
        for (int i = 0; i < m.Pontuais.Length; i++)
        {
            var p = m.Pontuais[i];
            bool temCarga = p.G1 != 0 || p.G2 != 0 || p.Q != 0;
            if (p.G1 < 0 || p.G2 < 0 || p.Q < 0) e.Add($"carga pontual {i + 1}: valores negativos");
            if (temCarga && (p.X <= 0 || p.X >= m.VaoCm / 100.0))
                e.Add($"carga pontual {i + 1}: x = {F(p.X)} m fora do vão (0 < x < {F(m.VaoCm / 100.0)} m)");
        }
        if (!m.Lajes.Any(l => !l.Incompativel)) e.Add("nenhuma laje compatível para dimensionar");
        foreach (var l in m.Lajes.Where(l => !l.Incompativel))
        {
            if (string.IsNullOrWhiteSpace(l.Modelo)) e.Add($"{l.Rotulo}: escolha o modelo da laje (LPxx)");
            else if (!TabelasVPL.Lajes.ContainsKey(l.Modelo)) e.Add($"{l.Rotulo}: modelo \"{l.Modelo}\" inválido");
            if (l.VaoLajeCm <= 0) e.Add($"{l.Rotulo}: informe o vão da laje");
            if (l.Rev < 0 || l.Acd < 0) e.Add($"{l.Rotulo}: revestimento/acidental negativo");
            if (!TabelasVPL.Usos.ContainsKey(l.Uso)) e.Add($"{l.Rotulo}: uso \"{l.Uso}\" inválido");
        }
        return e;
    }

    /// <summary>
    /// Devolve o grupo com as entradas aplicadas: EntradaBase e cada cenário recebem CAA/fck (obra ou
    /// sobrescrita), vão, parede, pontuais e os dados da sua laje. Lança se <see cref="Validar"/> falha.
    /// </summary>
    public static GrupoViga Aplicar(GrupoViga g, EntradasObra obra, EntradasMarca m)
    {
        if (g.EntradaBase is null) throw new InvalidOperationException($"{g.Rotulo}: seção incompleta no modelo");
        var erros = Validar(obra, m);
        if (erros.Count > 0) throw new ArgumentException($"{g.Rotulo}: {string.Join("; ", erros)}");

        var o = m.SobrescreverObra ? new EntradasObra { Caa = m.Caa, Fck = m.Fck, Fckj = m.Fckj, FckCp = m.FckCp } : obra;
        var baseE = g.EntradaBase with
        {
            Caa = o.Caa, Fck = o.Fck, Fckj = o.Fckj, FckCp = o.FckCp,
            Vao = m.VaoCm / 100.0, HPar = m.HPar, BCapa = m.BCapa,
            Pontuais = new[] { Copia(m.Pontuais, 0), Copia(m.Pontuais, 1) },
        };

        var cenarios = new List<CenarioLaje>();
        foreach (var l in m.Lajes)
        {
            var orig = g.Cenarios.FirstOrDefault(c => c.Laje.Rotulo == l.Rotulo);
            var entrada = baseE with
            {
                Laje = l.Modelo, Capa = l.Capa, VaoLaje = l.VaoLajeCm / 100.0, Rev = l.Rev, Acd = l.Acd, Uso = l.Uso,
            };
            if (orig is not null)
                cenarios.Add(orig with { Entrada = entrada });
            else
            {
                bool incomp = g.Secao?.Hsup is double hs && hs < EspessuraNominal(l.Modelo) - 0.05;
                var laje = new LajeLida { Marca = l.Rotulo, Modelo = l.Modelo, CapaCm = l.Capa, VaoLajeCm = l.VaoLajeCm };
                cenarios.Add(new CenarioLaje(laje, l.NPecas, entrada, new[] { $"{l.Rotulo}: laje informada à mão ({l.Modelo})" }, incomp));
            }
        }
        return new GrupoViga
        {
            Marca = g.Marca, Instancias = g.Instancias, Histograma = g.Histograma, VaoCm = m.VaoCm, Secao = g.Secao,
            EntradaBase = baseE, Cenarios = cenarios, Avisos = g.Avisos,
        };
    }
}
