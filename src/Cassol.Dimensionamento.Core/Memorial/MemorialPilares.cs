using System.Globalization;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Leitura;

namespace Cassol.Dimensionamento.Core.Memorial;

/// <summary>Um pilar do pórtico para o memorial (PI6d): as cargas efetivas da REV.09, a seção final e o resultado do P-Calc.</summary>
public sealed record PilarMemorial
{
    public string Nome { get; init; } = "";
    public long Id { get; init; }
    public PilarNoPortico Pilar { get; init; } = null!;
    public SecaoPilar Secao { get; init; } = null!;
    public CargasRev09 Cargas { get; init; } = new();
    public bool CargasEditadas { get; init; }
    public double MTopo { get; init; }
    public double MBase { get; init; }
    /// <summary>ρ = As/Ac do arranjo aprovado (RESUMO!J); null = não arma / sem resultado.</summary>
    public double? Rho { get; init; }
    public string Arranjo { get; init; } = "";
    public double? AsCm2 { get; init; }
    public double? Fs { get; init; }
    public string Status { get; init; } = "";
    public string Origem { get; init; } = "";
    public IReadOnlyList<string> Avisos { get; init; } = Array.Empty<string>();
    /// <summary>Linhas do detalhe (P-Calc, tentativas de seção…) — vão na aba Plugin.</summary>
    public IReadOnlyList<string> Detalhe { get; init; } = Array.Empty<string>();
}

/// <summary>Cabeçalho do memorial do pórtico.</summary>
public sealed record InfoPortico(string Obra, string Portico, string Versao, DateTime Data);

/// <summary>Um arquivo REV.09: até 25 pilares (abas P1…P25) com a DADOS DA OBRA comum.</summary>
public sealed class ArquivoRev09
{
    public int Parte { get; init; }
    public List<PilarMemorial> Pilares { get; } = new();
    public ObraPilares Obra { get; } = new() { Vigas = new() };
    public List<EntradaPilar> Entradas { get; } = new();
    /// <summary>B5 (utilidades) / D5 (acidental) digitados na aba quando diferem da DADOS DA OBRA (null = a fórmula da planilha).</summary>
    public List<(double? B5, double? D5)> Sobrescritas { get; } = new();
    public List<SecaoPilar> SecoesNovas { get; } = new();
    public List<string> Itens { get; } = new();           // utilidades da cobertura (O3:P7)
    public List<double> ItensKgf { get; } = new();
    public List<string> Observacoes { get; } = new();
    /// <summary>Fz da planilha (o que o Excel vai dar) e do plugin, por aba.</summary>
    public List<(double FzMaxRev, double FzMinRev, double FzMaxPlugin, double FzMinPlugin)> Conferencia { get; } = new();
}

/// <summary>
/// PI6d (docs/21) — memorial dos pilares = a própria planilha "PILARES - LEVANTAMENTO DE ESFORÇOS REV.09" preenchida (opção (a),
/// 2026-12-11): uma aba P{n} por pilar do pórtico (as mesmas entradas que o plugin calcula — CargasRev09Modelo.ParaRev09), a
/// DADOS DA OBRA comum (lajes por LP/capa/SC, vigas por seção), RESUMO!J = ρ do P-Calc (→ TAXA), seção fora do catálogo
/// acrescentada na tabela SEÇÃO_PILAR. Utilidades/acidental diferentes por pilar → B5/D5 digitados na aba. Cobertura não
/// considerada com sucção mantida → B4 vazio, D4 = área da sucção, D5 = 0 (a planilha dá o mesmo Fz mín do plugin).
/// Aba "Plugin" com o resultado do P-Calc. Mais de 25 pilares (ou de 26 lajes/vigas distintas) → mais de um arquivo.
/// </summary>
public static class MemorialPilares
{
    public const int MaxAbas = 25;
    public const int MaxLinhasObra = 26;                  // tabelas LAJES/VIGAS/ARRIMO da DADOS DA OBRA (linhas 2–27)
    public const int LinhaSecaoLivre = 44;                // 1ª linha vazia da tabela SEÇÃO_PILAR (H1:K44) da planilha-modelo
    public const string Recurso = "Cassol.Dimensionamento.Core.modelo_pilares.xlsx";
    public const string AbaObra = "DADOS DA OBRA ", AbaResumo = "RESUMO ", AbaBases = "BASES ";
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Células de entrada da aba do pilar (as do validador tests/validar_excel_pilares.py).</summary>
    public static IEnumerable<string> CelulasEntrada()
    {
        foreach (var c in new[] { "C1", "B2", "D2", "B4", "D4", "K3", "K4", "K5", "B8", "C8", "H11", "H12", "H13" }) yield return c;
        for (int i = 11; i <= 16; i++) { yield return $"B{i}"; yield return $"C{i}"; }
        for (int i = 19; i <= 28; i++) foreach (var col in "ABCD") yield return $"{col}{i}";
        for (int i = 31; i <= 35; i++) { yield return $"B{i}"; yield return $"C{i}"; }
        foreach (var col in "ABCD") { yield return $"{col}38"; yield return $"{col}41"; }
    }

    public static byte[] Modelo()
    {
        using var s = typeof(MemorialPilares).Assembly.GetManifestResourceStream(Recurso)
                      ?? throw new InvalidOperationException("planilha-modelo REV.09 não embutida");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    public static string NomeArquivo(string portico, int parte, int partes)
    {
        string p = string.Concat((portico ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)).Trim();
        return $"PILARES - LEVANTAMENTO DE ESFORÇOS{(p.Length > 0 ? " - " + p : "")}{(partes > 1 ? $" ({parte} de {partes})" : "")}.xlsx";
    }

    private static bool Igual(double a, double b) => Math.Abs(a - b) <= 1e-9 * Math.Max(1.0, Math.Abs(a));

    /// <summary>Distribui os pilares em arquivos e monta as entradas de cada aba.</summary>
    public static List<ArquivoRev09> Montar(IReadOnlyList<PilarMemorial> pilares, BasesPilares? bases = null)
    {
        bases ??= BasesPilares.Padrao;
        var conv = pilares.Select(p =>
        {
            var (e, ob) = CargasRev09Modelo.ParaRev09(p.Cargas, p.Pilar, p.Secao);
            return (P: p, E: e, Ob: ob);
        }).ToList();

        var arquivos = new List<ArquivoRev09>();
        var lajesArq = new List<(string Lp, double Cp, double Sc)>();
        var vigasArq = new List<double>();
        ArquivoRev09? a = null;
        foreach (var (p, e, ob) in conv)
        {
            var lajes = ob.Lajes.Select(l => ((string)l.Lp!, Convert.ToDouble(l.Cp, CultureInfo.InvariantCulture), Convert.ToDouble(l.Sobrecarga, CultureInfo.InvariantCulture))).ToList();
            var secoes = ob.Vigas.Select(v => Convert.ToDouble(v.Secao, CultureInfo.InvariantCulture)).ToList();
            bool cabe = a is not null && a.Pilares.Count < MaxAbas &&
                        lajesArq.Union(lajes).Count() <= MaxLinhasObra && vigasArq.Union(secoes).Count() <= MaxLinhasObra;
            if (!cabe)
            {
                a = new ArquivoRev09 { Parte = arquivos.Count + 1 };
                arquivos.Add(a);
                lajesArq = new();
                vigasArq = new();
                // DADOS DA OBRA: a cobertura do 1º pilar que a considera (senão a do 1º)
                var cobBase = conv.Select(x => x.P.Cargas.Cobertura).FirstOrDefault(c => c.Considerar) ?? p.Cargas.Cobertura;
                a.Obra.Utilidades = cobBase.UtilidadesTotal;
                a.Obra.Acidental = cobBase.Acidental;
                a.Obra.VaoTercas = cobBase.VaoTercas;
                a.Obra.TipoTelha = cobBase.TipoTelha;
                foreach (var it in cobBase.Utilidades) { a.Itens.Add(it.Nome); a.ItensKgf.Add(it.KgfM2); }
            }

            // lajes e vigas renumeradas na tabela comum do arquivo
            var nl = new List<(object?, object?)>();
            foreach (var (num, area) in e.Lajes)
            {
                int k = (int)Convert.ToDouble(num, CultureInfo.InvariantCulture) - 1;
                var chave = lajes[k];
                int g = lajesArq.IndexOf(chave);
                if (g < 0)
                {
                    lajesArq.Add(chave);
                    g = lajesArq.Count - 1;
                    a.Obra.Lajes.Add(new LajeObra { Numero = (double)(g + 1), Lp = chave.Item1, Cp = chave.Item2, Sobrecarga = chave.Item3 });
                }
                nl.Add(((double)(g + 1), area));
            }
            e.Lajes = nl;
            var nv = new List<(object?, object?, object?, object?)>();
            foreach (var (num, comp, rep, reac) in e.Vigas)
            {
                int k = (int)Convert.ToDouble(num, CultureInfo.InvariantCulture) - 1;
                double s = secoes[k];
                int g = vigasArq.FindIndex(x => Igual(x, s));
                if (g < 0)
                {
                    vigasArq.Add(s);
                    g = vigasArq.Count - 1;
                    a.Obra.Vigas.Add(((double)(g + 1), s));
                }
                nv.Add(((double)(g + 1), comp, rep, reac));
            }
            e.Vigas = nv;

            // cabeçalho da aba
            e.Numero = p.Nome;
            e.MomentoTopo = p.MTopo;
            e.MomentoBase = p.MBase;
            e.Pcalc = p.Rho ?? 0.0;

            double? b5 = null, d5 = null;
            var cob = p.Cargas.Cobertura;
            if (!cob.Considerar && p.Cargas.AreaSuccaoM2 > 0)
            {
                // sucção mantida sem a cobertura: E4 = 0 (tipo vazio → IFERROR), E5 = 0 (D5 = 0), H5 = −D4·0,08
                e.TipoCob = null;
                e.AreaCob = p.Cargas.AreaSuccaoM2;
                d5 = 0.0;
            }
            else if (cob.Considerar)
            {
                if (!Igual(cob.UtilidadesTotal, a.Obra.Utilidades)) b5 = cob.UtilidadesTotal;
                if (!Igual(cob.Acidental, a.Obra.Acidental)) d5 = cob.Acidental;
                if ((!Igual(cob.VaoTercas, a.Obra.VaoTercas) || !string.Equals(cob.TipoTelha, a.Obra.TipoTelha, StringComparison.OrdinalIgnoreCase)) &&
                    cob.TipoCob.StartsWith("TERÇA W", StringComparison.OrdinalIgnoreCase))
                    a.Observacoes.Add($"{p.Nome}: vão entre terças / tipo de telha diferentes dos da DADOS DA OBRA — a planilha usa os da obra");
            }

            // seção fora da tabela SEÇÃO_PILAR → linha nova
            if (!bases.SecaoPilar.Any(l => l.Length > 0 && FuncoesExcel.CritIgual(l[0], p.Secao.Nome)) &&
                !a.SecoesNovas.Any(s => string.Equals(s.Nome, p.Secao.Nome, StringComparison.OrdinalIgnoreCase)))
                a.SecoesNovas.Add(p.Secao);

            a.Pilares.Add(p);
            a.Entradas.Add(e);
            a.Sobrescritas.Add((b5, d5));

            // conferência: o que a planilha vai calcular (obra comum + B5/D5 da aba; volume pelo catálogo / linha nova) × o plugin
            var obraAba = new ObraPilares
            {
                Utilidades = b5 ?? a.Obra.Utilidades, Acidental = d5 ?? a.Obra.Acidental, VaoTercas = a.Obra.VaoTercas,
                TipoTelha = a.Obra.TipoTelha, Lajes = a.Obra.Lajes, Vigas = a.Obra.Vigas, Arrimos = a.Obra.Arrimos,
            };
            var basesArq = ComSecoes(bases, a.SecoesNovas);
            var conf = e.ComSecao(e.Secao);
            conf.AreaSecao = null;                                  // o volume pelo PROCV, como na planilha
            var rev = LevantamentoPilar.Calcular(conf, obraAba, basesArq);
            var plug = CargasRev09Modelo.Calcular(p.Cargas, p.Pilar, p.Secao);
            a.Conferencia.Add((rev.FzMax, rev.FzMin, plug.FzMax, plug.FzMin));
            if (!Igual(rev.FzMax, plug.FzMax) || !Igual(rev.FzMin, plug.FzMin))
                a.Observacoes.Add($"{p.Nome}: a planilha dá Fz {F(rev.FzMax)} / {F(rev.FzMin)} e o plugin {F(plug.FzMax)} / {F(plug.FzMin)} tf");
        }
        return arquivos;
    }

    /// <summary>Catálogo com as linhas novas da SEÇÃO_PILAR (no fim da tabela, como na planilha).</summary>
    private static BasesPilares ComSecoes(BasesPilares b, IReadOnlyList<SecaoPilar> novas) => new()
    {
        DadosLaje = b.DadosLaje, FechamentoLateral = b.FechamentoLateral, TipoCob = b.TipoCob, TipoTelhas = b.TipoTelhas,
        TercaWPesoW = b.TercaWPesoW,
        SecaoPilar = b.SecaoPilar.Concat(novas.Select(s => new object?[] { s.Nome, s.B, s.H, s.B * s.H })).ToList(),
    };

    private static string F(double v, string f = "0.##") => v.ToString(f, Br);

    /// <summary>Planilha REV.09 preenchida (uma por arquivo).</summary>
    public static byte[] Gerar(ArquivoRev09 a, InfoPortico info, int partes = 1)
    {
        using var x = PlanilhaXlsx.Abrir(Modelo());
        bool trocouFormula = false;

        void Por(string aba, string cel, object? v, bool podeFormula = false)
        {
            if (!podeFormula && x.TemFormula(aba, cel))
                throw new InvalidOperationException($"{aba}!{cel} tem fórmula na planilha-modelo — não é célula de entrada");
            switch (v)
            {
                case null: x.Apagar(aba, cel); break;
                case string s when s.Length == 0: x.Apagar(aba, cel); break;
                case string s: x.Definir(aba, cel, s); break;
                default: x.Definir(aba, cel, Convert.ToDouble(v, CultureInfo.InvariantCulture)); break;
            }
        }

        // abas dos pilares (as que sobram ficam vazias)
        for (int n = 1; n <= MaxAbas; n++)
        {
            string aba = $"P{n}";
            var e = n <= a.Entradas.Count ? a.Entradas[n - 1] : null;
            if (e is null)
            {
                foreach (var c in CelulasEntrada()) Por(aba, c, null);
                Por(AbaResumo, $"J{2 + n}", 0.0);
                continue;
            }
            Por(aba, "C1", e.Numero); Por(aba, "B2", e.Secao); Por(aba, "D2", e.Altura);
            Por(aba, "B4", e.TipoCob); Por(aba, "D4", e.AreaCob);
            Por(aba, "K3", e.Condutor150); Por(aba, "K4", e.Condutor200); Por(aba, "K5", e.Condutor250);
            Por(aba, "B8", e.AlpendreArea); Por(aba, "C8", e.AlpendreUtil);
            for (int k = 0; k < 6; k++)
            {
                var (b, c) = k < e.Lajes.Count ? e.Lajes[k] : (null, null);
                Por(aba, $"B{11 + k}", b); Por(aba, $"C{11 + k}", c);
            }
            for (int k = 0; k < 10; k++)
            {
                var (va, vb, vc, vd) = k < e.Vigas.Count ? e.Vigas[k] : (null, null, null, null);
                Por(aba, $"A{19 + k}", va); Por(aba, $"B{19 + k}", vb); Por(aba, $"C{19 + k}", vc); Por(aba, $"D{19 + k}", vd);
            }
            for (int k = 0; k < 5; k++)
            {
                var (b, c) = k < e.Arrimos.Count ? e.Arrimos[k] : (null, null);
                Por(aba, $"B{31 + k}", b); Por(aba, $"C{31 + k}", c);
            }
            for (int k = 0; k < 4; k++) { Por(aba, $"{"ABCD"[k]}38", e.Escada[k]); Por(aba, $"{"ABCD"[k]}41", e.Fechamento[k]); }
            Por(aba, "H11", e.AlturaTramo); Por(aba, "H12", e.MomentoTopo); Por(aba, "H13", e.MomentoBase);
            var (b5, d5) = a.Sobrescritas[n - 1];
            if (b5 is double vb5) { Por(aba, "B5", vb5, podeFormula: true); trocouFormula = true; }
            if (d5 is double vd5) { Por(aba, "D5", vd5, podeFormula: true); trocouFormula = true; }
            Por(AbaResumo, $"J{2 + n}", e.Pcalc);
        }

        // DADOS DA OBRA
        for (int k = 0; k < MaxLinhasObra; k++)
        {
            int l = 2 + k;
            var lj = k < a.Obra.Lajes.Count ? a.Obra.Lajes[k] : null;
            Por(AbaObra, $"A{l}", lj?.Numero); Por(AbaObra, $"B{l}", lj?.Lp); Por(AbaObra, $"C{l}", lj?.Cp); Por(AbaObra, $"D{l}", lj?.Sobrecarga);
            var (g, h) = k < a.Obra.Vigas.Count ? a.Obra.Vigas[k] : (null, null);
            Por(AbaObra, $"G{l}", g); Por(AbaObra, $"H{l}", h);
            Por(AbaObra, $"J{l}", null); Por(AbaObra, $"K{l}", null); Por(AbaObra, $"L{l}", null);
        }
        Por(AbaObra, "P2", a.Obra.Utilidades); Por(AbaObra, "P8", a.Obra.Acidental);
        Por(AbaObra, "P11", a.Obra.VaoTercas); Por(AbaObra, "P12", a.Obra.TipoTelha);
        // utilidades em itens (informativo: a soma está em P2); mais de 5 → os demais juntos na última linha
        for (int k = 0; k < 5; k++)
        {
            string? nome = null; double? kg = null;
            if (a.Itens.Count <= 5 && k < a.Itens.Count) { nome = a.Itens[k]; kg = a.ItensKgf[k]; }
            else if (a.Itens.Count > 5) { if (k < 4) { nome = a.Itens[k]; kg = a.ItensKgf[k]; } else { nome = "Outros (" + string.Join(", ", a.Itens.Skip(4)) + ")"; kg = a.ItensKgf.Skip(4).Sum(); } }
            Por(AbaObra, $"O{3 + k}", nome); Por(AbaObra, $"P{3 + k}", kg);
        }

        // seções fora do catálogo → linhas novas na tabela SEÇÃO_PILAR
        for (int k = 0; k < a.SecoesNovas.Count; k++)
        {
            var s = a.SecoesNovas[k];
            int l = LinhaSecaoLivre + k;
            Por(AbaBases, $"H{l}", s.Nome); Por(AbaBases, $"I{l}", s.B); Por(AbaBases, $"J{l}", s.H);
            if (!x.TemFormula(AbaBases, $"K{l}")) Por(AbaBases, $"K{l}", s.B * s.H);
        }
        if (a.SecoesNovas.Count > 1) x.RedimensionarTabela("SEÇÃO_PILAR", $"H1:K{LinhaSecaoLivre + a.SecoesNovas.Count - 1}");

        if (trocouFormula) x.RemoverCadeiaDeCalculo();
        x.AdicionarAba(Memoriais.AbaPlugin, LinhasPlugin(a, info, partes),
                       new double[] { 10, 16, 12, 12, 12, 18, 11, 16, 12, 12, 10, 10, 16, 10, 9, 10, 8, 12, 60 });
        x.RecalcularAoAbrir();
        return x.Bytes();
    }

    private static List<IReadOnlyList<object?>> LinhasPlugin(ArquivoRev09 a, InfoPortico info, int partes)
    {
        var l = new List<IReadOnlyList<object?>>
        {
            new object?[] { "Memorial dos pilares gerado pelo plugin Cassol Dimensionamento (Revit) — REV.09 preenchida + resultado do P-Calc" },
            new object?[] { "Os valores da planilha são recalculados pelo Excel ao abrir o arquivo. TAXA (RESUMO) = MROUND(ρ·8000 + 20; 10) com ρ do P-Calc." },
            Array.Empty<object?>(),
            new object?[] { "Obra", info.Obra },
            new object?[] { "Pórtico", info.Portico + (partes > 1 ? $" (arquivo {a.Parte} de {partes})" : "") },
            new object?[] { "Data", info.Data.ToString("dd/MM/yyyy HH:mm", Br) },
            new object?[] { "Versão do plugin", info.Versao },
            Array.Empty<object?>(),
            new object?[] { "Aba", "Pilar", "Id Revit", "Seção modelo", "Seção final", "Origem", "Altura (m)", "Cargas",
                            "Fz máx (tf)", "Fz mín (tf)", "Mk topo", "Mk base", "Arranjo", "As (cm²)", "ρ (%)", "TAXA-CA", "FS", "Resultado", "Avisos" },
        };
        for (int i = 0; i < a.Pilares.Count; i++)
        {
            var p = a.Pilares[i];
            var c = a.Conferencia[i];
            l.Add(new object?[]
            {
                $"P{i + 1}", p.Nome, (double)p.Id, p.Pilar.Secao.Nome, p.Secao.Nome, p.Origem, (p.Pilar.AlturaLivreCm ?? 0) / 100.0,
                p.CargasEditadas ? "EDITADAS" : p.Cargas.Cobertura.Considerar ? "auto (c/ cobertura)" : "auto",
                Math.Round(c.FzMaxPlugin, 3), Math.Round(c.FzMinPlugin, 3), Math.Round(p.MTopo, 3), Math.Round(p.MBase, 3), p.Arranjo,
                p.AsCm2 is double ac ? Math.Round(ac, 2) : null, p.Rho is double r ? Math.Round(r * 100, 3) : null,
                p.Rho is double r2 ? LevantamentoPilar.TaxaCA(r2) : null, p.Fs is double fs ? Math.Round(fs, 3) : null, p.Status,
                string.Join(" · ", p.Avisos),
            });
        }
        var obs = new List<string>(a.Observacoes);
        for (int i = 0; i < a.Pilares.Count; i++)
        {
            var (b5, d5) = a.Sobrescritas[i];
            var p = a.Pilares[i];
            if (!p.Cargas.Cobertura.Considerar && p.Cargas.AreaSuccaoM2 > 0)
                obs.Add($"P{i + 1} ({p.Nome}): cobertura NÃO considerada — sucção mantida: B4 vazio, D4 = área da sucção ({F(p.Cargas.AreaSuccaoM2)} m²), D5 = 0");
            else
            {
                if (b5 is double u) obs.Add($"P{i + 1} ({p.Nome}): utilidades da cobertura {F(u, "0.#")} kgf/m² digitadas em B5 (a obra tem {F(a.Obra.Utilidades, "0.#")})");
                if (d5 is double d) obs.Add($"P{i + 1} ({p.Nome}): acidental da cobertura {F(d, "0.#")} kgf/m² digitada em D5 (a obra tem {F(a.Obra.Acidental, "0.#")})");
            }
        }
        if (a.SecoesNovas.Count > 0)
            obs.Add($"Seções fora do catálogo acrescentadas na tabela SEÇÃO_PILAR (aba BASES, oculta): {string.Join(", ", a.SecoesNovas.Select(s => s.Nome))}");
        if (obs.Count > 0)
        {
            l.Add(Array.Empty<object?>());
            l.Add(new object?[] { "ATENÇÃO" });
            l.AddRange(obs.Select(o => (IReadOnlyList<object?>)new object?[] { "", o }));
        }
        foreach (var p in a.Pilares.Where(p => p.Detalhe.Count > 0))
        {
            l.Add(Array.Empty<object?>());
            l.Add(new object?[] { "Detalhe", p.Nome });
            l.AddRange(p.Detalhe.Select(d => (IReadOnlyList<object?>)new object?[] { "", d }));
        }
        return l;
    }
}
