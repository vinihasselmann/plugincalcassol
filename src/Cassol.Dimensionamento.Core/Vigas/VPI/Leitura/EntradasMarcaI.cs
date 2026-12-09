using Cassol.Dimensionamento.Core.Vigas.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;

/// <summary>Um lado do par de lajes, como editado na janela da I (vão em cm; cargas em kgf/m²).</summary>
public sealed record EntradasLadoI
{
    public string Rotulo { get; init; } = "";
    /// <summary>LPxx; editável só no lado informado à mão (peça de borda).</summary>
    public string Modelo { get; init; } = "";
    /// <summary>Lado sem laje no modelo — o projetista informa.</summary>
    public bool Manual { get; init; }
    public double VaoLajeCm { get; init; }
    public double Rev { get; init; }
    public double Acd { get; init; }
}

/// <summary>Um cenário (par de lajes) da marca na janela da I.</summary>
public sealed record EntradasParI
{
    public string Rotulo { get; init; } = "";
    public int NPecas { get; init; }
    public double Capa { get; init; } = 5;
    public string Uso { get; init; } = "comercial";
    public EntradasLadoI Esq { get; init; } = new();
    public EntradasLadoI Dir { get; init; } = new();
}

/// <summary>Entradas de uma Marca de tipo da I. Além do que a T tem: cargas distribuídas extras SC-G1/SC-G2/SC-Q
/// (C56:C58, tf/m — I11).</summary>
public sealed record EntradasMarcaI
{
    public string Marca { get; init; } = "";
    public bool SobrescreverObra { get; init; }
    public string Caa { get; init; } = "II";
    public double Fck { get; init; } = 50;
    public double Fckj { get; init; } = 35;
    public double FckCp { get; init; } = 40;
    public double VaoCm { get; init; }
    public double HPar { get; init; }
    /// <summary>Engastamento esq./dir. (C67/C68): 0 = apoiado (I12).</summary>
    public double EngE { get; init; }
    public double EngD { get; init; }
    /// <summary>SC-G1 (permanente pouco variável), SC-G2 (permanente pós-solidarização), SC-Q (acidental) — tf/m.</summary>
    public double ScG1 { get; init; }
    public double ScG2 { get; init; }
    public double ScQ { get; init; }
    /// <summary>b.capa (C52, cm) — digitável por marca (M1, 2026-12-03); padrão 40 (RI9).</summary>
    public double BCapa { get; init; } = 40;
    /// <summary>Até 2 cargas pontuais (x em m; G1/G2/Q em tf) — M2, extensão nossa (a planilha não calcula).</summary>
    public CargaPontualI[] Pontuais { get; init; } = { new(), new() };
    public IReadOnlyList<EntradasParI> Pares { get; init; } = Array.Empty<EntradasParI>();
}

/// <summary>Ponte GrupoVigaI ↔ janela de entradas da I (sem WPF/Revit; testável).</summary>
public static class EditorEntradasI
{
    public static readonly IReadOnlyList<string> Caas = new[] { "I", "II", "III", "IV" };
    public static IReadOnlyList<string> Usos => TabelasVPI.Psi.Keys.ToList();
    /// <summary>Modelos do combo: "0" = sem laje (linha 0 da planilha — SL5, docs/19) + LPxx.</summary>
    public static IReadOnlyList<string> ModelosLaje => TabelasVPI.Lajes.Keys.ToList();
    public const string SemLaje = "0";

    /// <summary>"Sem laje" (SL5): lados informados à mão viram "0" com vão/rev./acd 0; com os dois lados "0" a capa vira 0
    /// (SL-b, editável — na T o otimizador calcula com a capa simbólica 0,001, SL-e).</summary>
    public static EntradasParI SemLajeNosLadosManuais(EntradasParI p)
    {
        EntradasLadoI Z(EntradasLadoI l) => l.Manual ? l with { Modelo = SemLaje, VaoLajeCm = 0, Rev = 0, Acd = 0 } : l;
        var r = p with { Esq = Z(p.Esq), Dir = Z(p.Dir) };
        return r.Esq.Modelo == SemLaje && r.Dir.Modelo == SemLaje ? r with { Capa = 0 } : r;
    }

    public static EntradasMarcaI Inicial(GrupoVigaI g, EntradasObra obra, PadroesProjeto padroes)
    {
        var b = g.EntradaBase;
        EntradasLadoI Manual(string rotulo) => new()
        {
            Rotulo = rotulo, Modelo = "", Manual = true, VaoLajeCm = Math.Round(padroes.Base.VaoLaje * 100, 2),
            Rev = padroes.Rev, Acd = padroes.Base.Acd,
        };
        var pares = g.Cenarios.Select(c => new EntradasParI
        {
            Rotulo = c.Rotulo, NPecas = c.NPecas, Capa = c.Entrada.Capa, Uso = c.Entrada.Uso,
            Esq = new EntradasLadoI
            {
                Rotulo = c.LajeE?.Rotulo ?? "", Modelo = c.Entrada.LajeE, VaoLajeCm = Math.Round(c.Entrada.VaoLajeE * 100, 2),
                Rev = c.Entrada.RevE, Acd = c.Entrada.AcdE,
            },
            Dir = c.LajeD is null ? Manual("(informar)") : new EntradasLadoI
            {
                Rotulo = c.LajeD.Rotulo, Modelo = c.Entrada.LajeD, VaoLajeCm = Math.Round(c.Entrada.VaoLajeD * 100, 2),
                Rev = c.Entrada.RevD, Acd = c.Entrada.AcdD,
            },
        }).ToList();
        if (pares.Count == 0 && b is not null)
            pares.Add(new EntradasParI
            {
                Rotulo = "(manual)", NPecas = g.Instancias.Count, Capa = padroes.CapaSeAusente, Uso = padroes.Base.Uso,
                Esq = Manual("(informar)"), Dir = Manual("(informar)"),
            });
        return new EntradasMarcaI
        {
            Marca = g.Rotulo, Caa = obra.Caa, Fck = obra.Fck, Fckj = obra.Fckj, FckCp = obra.FckCp,
            VaoCm = Math.Round((b?.Vao ?? 0) * 100, 2), HPar = b?.HPar ?? 0, EngE = b?.EngE ?? 0, EngD = b?.EngD ?? 0,
            ScG1 = b?.ScG1 ?? 0, ScG2 = b?.ScG2 ?? 0, ScQ = b?.ScQ ?? 0, BCapa = b?.BCapa ?? 40,
            Pares = pares,
            Pontuais = new[] { Copia(b?.Pontuais, 0), Copia(b?.Pontuais, 1) },
        };
    }

    private static CargaPontualI Copia(CargaPontualI[]? p, int i) => p is not null && i < p.Length ? p[i] with { } : new CargaPontualI();

    /// <summary>"Usar a mesma laje do outro lado" (peça de borda): copia o lado detectado para o lado manual.</summary>
    public static EntradasParI CopiarOutroLado(EntradasParI p) =>
        p.Dir.Manual && !p.Esq.Manual ? p with { Dir = p.Esq with { Rotulo = p.Esq.Rotulo + " (cópia)", Manual = true } }
        : p.Esq.Manual && !p.Dir.Manual ? p with { Esq = p.Dir with { Rotulo = p.Dir.Rotulo + " (cópia)", Manual = true } }
        : p;

    public static List<string> Validar(EntradasObra obra, EntradasMarcaI m)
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
        if (m.EngE < 0 || m.EngE > 1 || m.EngD < 0 || m.EngD > 1) e.Add("engaste entre 0 (apoiado) e 1 (engastado)");
        if (m.ScG1 < 0 || m.ScG2 < 0 || m.ScQ < 0) e.Add("cargas distribuídas (SC-G1/SC-G2/SC-Q) não podem ser negativas");
        if (m.BCapa <= 0) e.Add("b.capa precisa ser > 0");
        for (int i = 0; i < m.Pontuais.Length; i++)
        {
            var p = m.Pontuais[i];
            if (p.G1 < 0 || p.G2 < 0 || p.Q < 0) e.Add($"carga pontual {i + 1}: valores negativos");
            if (p.Ativa && (p.X <= 0 || p.X >= m.VaoCm / 100.0))
                e.Add($"carga pontual {i + 1}: x = {F(p.X)} m fora do vão (0 < x < {F(m.VaoCm / 100.0)} m)");
        }
        if (m.Pares.Count == 0) e.Add("nenhum par de lajes para dimensionar");
        foreach (var p in m.Pares)
        {
            if (!TabelasVPI.Psi.ContainsKey(p.Uso)) e.Add($"{p.Rotulo}: uso \"{p.Uso}\" inválido");
            if (!(p.Capa >= 0)) e.Add($"{p.Rotulo}: capa {F(p.Capa)} cm negativa");
            foreach (var (l, lado) in new[] { (p.Esq, "esquerda"), (p.Dir, "direita") })
            {
                if (string.IsNullOrWhiteSpace(l.Modelo)) e.Add($"{p.Rotulo}: escolha a laje do lado {lado} (LPxx, ou 0 = sem laje)");
                else if (!TabelasVPI.Lajes.ContainsKey(l.Modelo)) e.Add($"{p.Rotulo}: modelo \"{l.Modelo}\" ({lado}) inválido");
                if (l.VaoLajeCm < 0) e.Add($"{p.Rotulo}: vão da laje negativo ({lado})");   // 0 vale (SL5)
                if (l.Rev < 0 || l.Acd < 0) e.Add($"{p.Rotulo}: revestimento/acidental negativo ({lado})");
            }
        }
        return e;
    }

    /// <summary>Grupo com as entradas aplicadas (cenários completos). Lança se <see cref="Validar"/> falha.</summary>
    public static GrupoVigaI Aplicar(GrupoVigaI g, EntradasObra obra, EntradasMarcaI m)
    {
        if (g.Bloqueio is not null) throw new InvalidOperationException($"{g.Rotulo}: {g.Bloqueio}");
        if (g.EntradaBase is null) throw new InvalidOperationException($"{g.Rotulo}: seção incompleta no modelo");
        var erros = Validar(obra, m);
        if (erros.Count > 0) throw new ArgumentException($"{g.Rotulo}: {string.Join("; ", erros)}");

        var o = m.SobrescreverObra ? new EntradasObra { Caa = m.Caa, Fck = m.Fck, Fckj = m.Fckj, FckCp = m.FckCp } : obra;
        var baseE = g.EntradaBase with
        {
            Caa = o.Caa, Fck = o.Fck, Fckj = o.Fckj, FckCp = o.FckCp, Vao = m.VaoCm / 100.0, HPar = m.HPar,
            EngE = m.EngE, EngD = m.EngD, ScG1 = m.ScG1, ScG2 = m.ScG2, ScQ = m.ScQ, BCapa = m.BCapa,
            Pontuais = new[] { Copia(m.Pontuais, 0), Copia(m.Pontuais, 1) },
        };
        var cenarios = new List<CenarioI>();
        foreach (var p in m.Pares)
        {
            var entrada = baseE with
            {
                LajeE = p.Esq.Modelo, VaoLajeE = p.Esq.VaoLajeCm / 100.0, RevE = p.Esq.Rev, AcdE = p.Esq.Acd,
                LajeD = p.Dir.Modelo, VaoLajeD = p.Dir.VaoLajeCm / 100.0, RevD = p.Dir.Rev, AcdD = p.Dir.Acd,
                Capa = p.Capa, Uso = p.Uso,
            };
            var orig = g.Cenarios.FirstOrDefault(c => c.Rotulo == p.Rotulo);
            var avisos = new List<string>(orig?.Avisos ?? Array.Empty<string>());
            if (m.Pontuais.Any(x => x.Ativa))
            {
                avisos.Add("cargas pontuais: extensão do plugin (a planilha VP-I não calcula) — conferir");
                if (m.EngE > 0 || m.EngD > 0)
                    avisos.Add("cargas pontuais calculadas como viga biapoiada (a marca tem engaste > 0)");
            }
            bool semE = p.Esq.Modelo == SemLaje, semD = p.Dir.Modelo == SemLaje;
            if (semE && semD)
                avisos.Add($"{p.Rotulo}: sem laje nos dois lados — só peso próprio, capa, parede e cargas digitadas");
            foreach (var (l, lado) in new[] { (p.Esq, "esquerda"), (p.Dir, "direita") })
            {
                if (l.Modelo == SemLaje) { if (!(semE && semD)) avisos.Add($"{p.Rotulo}: lado {lado} sem laje"); }
                else if (l.Manual) avisos.Add($"{p.Rotulo}: laje do lado {lado} informada à mão ({l.Modelo})");
                if (l.Modelo != SemLaje && l.VaoLajeCm == 0) avisos.Add($"{p.Rotulo}: laje {l.Modelo} ({lado}) com vão 0 — não carrega a viga");
            }
            LajeLida Lida(EntradasLadoI l, LajeLida? det) =>
                det ?? new LajeLida { Marca = l.Rotulo, Modelo = l.Modelo, CapaCm = p.Capa, VaoLajeCm = l.VaoLajeCm };
            cenarios.Add(new CenarioI(Lida(p.Esq, orig?.LajeE), Lida(p.Dir, orig?.LajeD), p.NPecas, entrada, avisos));
        }
        return new GrupoVigaI
        {
            Marca = g.Marca, Instancias = g.Instancias, Histograma = g.Histograma, VaoCm = m.VaoCm, Secao = g.Secao,
            EntradaBase = baseE, Cenarios = cenarios, Avisos = g.Avisos, Bloqueio = g.Bloqueio,
        };
    }
}
