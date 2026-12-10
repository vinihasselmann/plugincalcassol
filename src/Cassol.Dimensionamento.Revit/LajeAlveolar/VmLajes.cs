using System.Collections.ObjectModel;
using System.Text;
using Cassol.Dimensionamento.Core.LajeAlveolar;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.LajeAlveolar;

/// <summary>Uma Marca de tipo de laje na janela "Dimensionar lajes" (J7b). Vão, SC e capa editáveis; resultado ao vivo.</summary>
public sealed class VmMarcaLaje : Observavel
{
    private readonly VmLajes _dono;
    private string _vao, _sc, _capa, _gamaA = "", _gamaB = "", _g3 = Num.Txt(NbrLP.G3Padrao), _fckCapa = Num.Txt(FckCapaPadrao), _p1 = "";
    /// <summary>fck da capa da calculadora NBR (C!D57) — padrão da planilha.</summary>
    public const double FckCapaPadrao = 40;
    private bool _gravar, _aceitarTroca, _aceitarAlveolos, _aceitarContinuidade;
    private ResultadoMarcaLP? _r;
    private string _erro = "";

    public MarcaLP Marca { get; }

    public VmMarcaLaje(VmLajes dono, MarcaLP m)
    {
        _dono = dono;
        Marca = m;
        var p0 = m.Pisos[0];
        double? vaoMax = m.Pisos.Where(p => p.Medicao.VaoCm is not null).Select(p => p.Medicao.VaoCm).Max();
        _vao = vaoMax is double v ? Num.Txt(Math.Round(v, 1)) : "";
        _sc = p0.Sc is double s ? Num.Txt(s) : "";
        _capa = p0.CapaCm is double c ? Num.Txt(c) : "";
        Recalcular();
        _gravar = _r?.Passou == true;
    }

    public string Rotulo => Marca.Marca.Length > 0 ? Marca.Marca : "(sem marca)";
    public string Lp => Marca.Pisos[0].Lp;
    public int NPisos => Marca.Pisos.Count;
    public string VaoMedido
    {
        get
        {
            var v = Marca.Pisos.Where(p => p.Medicao.VaoCm is not null).Select(p => p.Medicao.VaoCm!.Value).ToList();
            if (v.Count == 0) return "—";
            var fora = Marca.Pisos.FirstOrDefault(p => p.Medicao.VaoForaDoPadrao);     // 2026-12-10: viga faltando?
            return Num.Txt(Math.Round(v.Max(), 1)) +
                   (fora?.Medicao.VaoPredominanteCm is double pd ? $" ⚠ (predominante {Num.Txt(Math.Round(pd))})" : "");
        }
    }
    public string LajeVao => Marca.Pisos.Select(p => p.VaoParametroCm).FirstOrDefault(x => x is not null) is double lv ? Num.Txt(lv) : "—";
    public string CabosAtuais =>
        (Marca.Pisos[0].NCabosAtual is int n && Marca.Pisos[0].DiametroAtualMm is double d ? $"{n} x {Num.Txt(d)}mm" : "—") +
        (Marca.Pisos[0].NAlveolosAtual is int na && na > 0 ? $" + {na} alv." : "");

    /// <summary>Vão de cálculo (cm) — inicial = maior vão medido; editável.</summary>
    public string VaoCm { get => _vao; set { if (Definir(ref _vao, value)) Recalcular(); } }
    public string Sc { get => _sc; set { if (Definir(ref _sc, value)) Recalcular(); } }
    public string Capa { get => _capa; set { if (Definir(ref _capa, value)) Recalcular(); } }
    /// <summary>JC5: continuidade γM,A / γM,B (0 a &lt; 0,85) — só a calculadora NBR (LP20/LP26,5) usa. Usuário 2026-12-08: o
    /// plugin acha sozinho o menor γM que passa (automático) e preenche os campos; digitar um valor passa a calcular com o
    /// digitado; apagar um dos campos volta para o automático.</summary>
    public string GamaA { get => _gamaA; set { if (Definir(ref _gamaA, value)) GamaEditado(); } }
    public string GamaB { get => _gamaB; set { if (Definir(ref _gamaB, value)) GamaEditado(); } }
    private bool _gamaAuto = true;
    /// <summary>true = γM procurado pelo plugin; false = valores digitados.</summary>
    public bool GamaAutomatico => _gamaAuto;
    private void GamaEditado()
    {
        _gamaAuto = string.IsNullOrWhiteSpace(_gamaA) || string.IsNullOrWhiteSpace(_gamaB);
        Avisar(nameof(GamaAutomatico));
        Recalcular();
    }
    /// <summary>JK2: continuidade simples (momento negativo no apoio P1, kgf·m/m — bloco N:V da planilha, todas as LP). Como o γM:
    /// o plugin acha o MENOR P1 que passa e preenche; digitado → vale o digitado; apagar → automático.</summary>
    public string P1 { get => _p1; set { if (Definir(ref _p1, value)) { _p1Auto = string.IsNullOrWhiteSpace(_p1); Avisar(nameof(P1Automatico)); Recalcular(); } } }
    private bool _p1Auto = true;
    public bool P1Automatico => _p1Auto;
    /// <summary>Usuário 2026-12-08: g3 (revestimento, kgf/m²) padrão 200 e fck da capa padrão 40 MPa; vale o valor digitado.
    /// g3 só a calculadora NBR (LP20/LP26,5) usa; o fck da capa vale também para a continuidade simples (L6).</summary>
    public string G3 { get => _g3; set { if (Definir(ref _g3, value)) Recalcular(); } }
    public string FckCapa { get => _fckCapa; set { if (Definir(ref _fckCapa, value)) Recalcular(); } }
    public bool UsaNbr => NbrLP.Secoes.Contains(Lp);

    public ResultadoMarcaLP? Resultado => _r;
    public bool Passou => _r?.Passou == true;
    public bool TemSugestao => _r?.SugestaoLp is not null;
    public bool TemAlveolos => _r is { Passou: false, Alveolos: not null };
    public bool TemContinuidade => _r is { Passou: false, Continuidade: not null };
    public string ContinuidadeTexto => _r is null || _r.Passou ? "" : _r.Continuidade is { } k
        ? $"{k.Escolha} + P1 {Num.Txt(k.P1)} kgf·m/m (TAXA-CA {Num.Txt(Math.Round(k.TaxaCa, 2))} kg/m²)"
        : "continuidade não resolve";
    public string AlveolosTexto => _r is null || _r.Passou ? "" : _r.Alveolos is { } a
        ? (a.NAlveolos == 0
            ? $"{a.Escolha} sem preencher (NBR)"
            : $"{a.Escolha} + {a.NAlveolos} alvéolos, {Num.Txt(PlanoGravacaoLP.ComprimentoGravadoCm(a.Comprimento))} cm em cada apoio" +
              (a.Nbr is not null ? " (NBR)" : "")) + a.TextoContinuidade
        : "alvéolos não resolvem";
    public string ResultadoTexto => _erro.Length > 0 ? "✗ " + _erro : _r is null ? "—" : _r.Passou ? _r.Escolha : "NÃO PASSA";
    public string Motivo => _r is null || _r.Passou ? "" : string.Join("; ", _r.Motivos);
    public string Sugestao => _r?.SugestaoLp is null ? (_r is { Passou: false } ? "nenhuma LP mais espessa passa" : "")
        : $"{_r.SugestaoLp} {_r.SugestaoEscolha} — assento das vigas {Num.Txt(_r.AssentoAtual)} → {Num.Txt(_r.AssentoSugerido!.Value)} cm";
    /// <summary>"erro" | "passa" | "nao" — cor da linha.</summary>
    public string Estado => _erro.Length > 0 ? "erro" : Passou ? "passa" : "nao";

    /// <summary>Gravar os cabos desta marca (só se passa).</summary>
    public bool Gravar { get => _gravar && Passou; set { if (Definir(ref _gravar, value)) _dono.Contar(); } }
    /// <summary>J15/J17: o projetista aceita aumentar a LP → Aplicar altera o próprio tipo do piso (camada estrutural, Modelo,
    /// cabos da sugestão); o assento das vigas fica como aviso.</summary>
    public bool AceitarTroca
    {
        get => _aceitarTroca && TemSugestao;
        set
        {
            if (!Definir(ref _aceitarTroca, value)) return;
            if (value && _aceitarAlveolos) { _aceitarAlveolos = false; Avisar(nameof(AceitarAlveolos)); }   // exclusivas (J15)
            if (value && _aceitarContinuidade) { _aceitarContinuidade = false; Avisar(nameof(AceitarContinuidade)); }
            _dono.Contar();
        }
    }
    /// <summary>JA5 (RA5): o projetista aceita resolver com alvéolos preenchidos na fábrica → Aplicar grava os cabos da solução e
    /// ALVEOLO-Quantidade/Comprimento/Tipo nos tipos do piso. Exclusiva com AceitarTroca.</summary>
    public bool AceitarAlveolos
    {
        get => _aceitarAlveolos && TemAlveolos;
        set
        {
            if (!Definir(ref _aceitarAlveolos, value)) return;
            if (value && _aceitarTroca) { _aceitarTroca = false; Avisar(nameof(AceitarTroca)); }
            if (value && _aceitarContinuidade) { _aceitarContinuidade = false; Avisar(nameof(AceitarContinuidade)); }
            _dono.Contar();
        }
    }
    /// <summary>JK2: o projetista aceita a continuidade simples → Aplicar grava os cabos da solução e TAXA-CA (kg/m²) nos tipos do
    /// piso. Exclusiva com AceitarTroca e AceitarAlveolos.</summary>
    public bool AceitarContinuidade
    {
        get => _aceitarContinuidade && TemContinuidade;
        set
        {
            if (!Definir(ref _aceitarContinuidade, value)) return;
            if (value && _aceitarTroca) { _aceitarTroca = false; Avisar(nameof(AceitarTroca)); }
            if (value && _aceitarAlveolos) { _aceitarAlveolos = false; Avisar(nameof(AceitarAlveolos)); }
            _dono.Contar();
        }
    }

    /// <summary>No automático os campos não são lidos (o plugin procura); digitado: 0 a &lt; 0,85.</summary>
    private bool LerGama(string s, out double g)
    {
        g = 0;
        if (_gamaAuto) return true;
        return Num.TryLer(s, out g) && g >= 0 && g < 0.85;
    }

    private void Recalcular()
    {
        _erro = "";
        _r = null;
        if (!Num.TryLer(_vao, out var vao) || vao <= 0) _erro = "vão inválido";
        else if (!Num.TryLer(_sc, out var sc) || sc < 0) _erro = "sobrecarga inválida";
        else if (!Num.TryLer(_capa, out var capa) || capa < 0) _erro = "capa inválida";
        else if (!LerGama(_gamaA, out var ga)) _erro = "γM,A inválido (0 a 0,85)";
        else if (!LerGama(_gamaB, out var gb)) _erro = "γM,B inválido (0 a 0,85)";
        else if (!Num.TryLer(_g3, out var g3) || g3 < 0 || g3 > sc) _erro = "g3 inválido (0 a SC)";
        else if (!Num.TryLer(_fckCapa, out var fckC) || fckC <= 0) _erro = "fck capa inválido";
        else if (!_p1Auto && (!Num.TryLer(_p1, out var p1d) || p1d < 0)) _erro = "P1 inválido (≥ 0)";
        else
        {
            try
            {
                double? p1 = _p1Auto ? null : Num.TryLer(_p1, out var p1v) ? p1v : 0;
                _r = OtimizadorLP.DimensionarMarca(Marca.Marca, Lp, sc, capa, new[] { vao / 100 }, ga, gb, g3, fckC,
                                                   autoContinuidade: _gamaAuto, p1: p1);
                if (_p1Auto)                                    // mostra o P1 achado (0 se passa / sem solução)
                {
                    _p1 = Num.Txt(_r.Continuidade?.P1 ?? 0);
                    Avisar(nameof(P1));
                }
                if (_gamaAuto)                                  // mostra o γM achado (0 se passa sem continuidade / sem solução)
                {
                    var nbr = _r.Alveolos?.Nbr;
                    _gamaA = Num.Txt(nbr?.GamaA ?? 0);
                    _gamaB = Num.Txt(nbr?.GamaB ?? 0);
                    Avisar(nameof(GamaA)); Avisar(nameof(GamaB));
                }
            }
            catch (Exception ex) { _erro = ex.Message; }
        }
        foreach (var n in new[] { nameof(Resultado), nameof(Passou), nameof(TemSugestao), nameof(ResultadoTexto), nameof(Motivo),
                                  nameof(Sugestao), nameof(Estado), nameof(Gravar), nameof(AceitarTroca), nameof(Detalhes),
                                  nameof(TemAlveolos), nameof(AlveolosTexto), nameof(AceitarAlveolos),
                                  nameof(TemContinuidade), nameof(ContinuidadeTexto), nameof(AceitarContinuidade) })
            Avisar(n);
        _dono?.Contar();
    }

    /// <summary>Texto do painel de detalhes: resultado, avisos, cada piso com os comprimentos medidos e as vigas nas pontas.</summary>
    public string Detalhes
    {
        get
        {
            var sb = new StringBuilder();
            if (_r is not null)
            {
                sb.AppendLine(_r.Mensagem);
                sb.AppendLine($"q {Num.Txt(Math.Round(_r.Q, 1))} kgf/m² · M {Num.Txt(Math.Round(_r.Msd, 1))} kgf·m/m · V {Num.Txt(Math.Round(_r.Vsd, 1))} kgf/m");
                if (_r.Continuidade is { } k)                   // JK2
                {
                    sb.AppendLine($"Continuidade simples (bloco N:V da planilha): {k.Texto}");
                    sb.AppendLine($"   P1 {Num.Txt(k.P1)} kgf·m/m ({(_p1Auto ? "automático: menor que passa" : "digitado")}) · M+ {Num.Txt(Math.Round(k.M))} ≤ " +
                                  $"{Num.Txt(Math.Round(k.MMax))} kgf·m/m · V {Num.Txt(Math.Round(k.V))} ≤ {Num.Txt(Math.Round(k.VMax))} kgf/m · " +
                                  $"fck capa {Num.Txt(k.FckCapa)} → TAXA-CA {Num.Txt(Math.Round(k.TaxaCa, 2))} kg/m² (gravada ao aceitar)");
                }
                if (_r.Alveolos is { Nbr: { } nbr } alvN)
                {
                    sb.AppendLine($"Solução pela {alvN.Metodo}: {alvN.Texto}" +
                                  (alvN.NAlveolos > 0 ? $"; grava {Num.Txt(PlanoGravacaoLP.ComprimentoGravadoCm(alvN.Comprimento))} cm" : ""));
                    sb.AppendLine($"   q {Num.Txt(Math.Round(nbr.Q, 2))} + g3 {Num.Txt(Math.Round(nbr.G3, 2))} = {Num.Txt(Math.Round(nbr.Solicitante, 2))} kN/m² · " +
                                  $"γM,A {Num.Txt(nbr.GamaA)} γM,B {Num.Txt(nbr.GamaB)} ({(_gamaAuto ? "automático: menor que passa" : "digitado")})");
                    sb.AppendLine($"   sobrecarga admissível (kN/m²): cortante sem preench. {Num.Txt(Math.Round(nbr.VrdSem, 2))}" +
                                  (nbr.VrdCom is double vc ? $", com {nbr.NAlveolos} alv. {Num.Txt(Math.Round(vc, 2))}" : "") +
                                  $", MRd {Num.Txt(Math.Round(nbr.Mrd, 2))}, Mr {Num.Txt(Math.Round(nbr.Mr, 2))} → crítica {Num.Txt(Math.Round(nbr.Critica, 2))}" +
                                  $" ≥ 0,98·{Num.Txt(Math.Round(nbr.Solicitante, 2))}");
                    if (nbr.GamaA > 0 || nbr.GamaB > 0)
                        sb.AppendLine($"   armadura negativa na capa: A {Num.Txt(Math.Round(nbr.AsNegA, 2))} · B {Num.Txt(Math.Round(nbr.AsNegB, 2))} mm²/m" +
                                      $" → TAXA-CA {Num.Txt(nbr.TaxaCa)} kg/m² (gravada ao aceitar)");
                    foreach (var av in nbr.Avisos) sb.AppendLine("   ! " + av);
                }
                else if (_r.Alveolos is { } alv)
                    sb.AppendLine($"Alvéolos preenchidos (fábrica): {alv.Texto} — V {Num.Txt(Math.Round(alv.V))} kgf/m; VRk sem " +
                                  $"{Num.Txt(Math.Round(alv.VrkSem))}, com {alv.NAlveolos} alvéolos {Num.Txt(Math.Round(alv.VrkFabrica))} kgf/m " +
                                  $"(máx. {alv.NAlveolosMax} alvéolos); grava {Num.Txt(PlanoGravacaoLP.ComprimentoGravadoCm(alv.Comprimento))} cm");
                foreach (var a in _r.Avisos) sb.AppendLine("! " + a);
                if (EmTipoComAlveolos && (_r.Passou || _r.SugestaoLp is not null))
                    sb.AppendLine("! os pisos estão num tipo COM alvéolos preenchidos — ao gravar a solução sem alvéolos (passa ou LP " +
                                  "aumentada), voltam para o tipo de piso normal da marca (sem preenchimento)");
            }
            foreach (var a in Marca.Avisos) sb.AppendLine("! " + a);
            foreach (var p in Marca.Pisos)
            {
                var md = p.Medicao;
                sb.AppendLine();
                sb.AppendLine($"Piso {p.Id} — {p.Tipo} — {Num.Txt(Math.Round(p.AreaM2, 1))} m² — vão medido {(md.VaoCm is double v ? Num.Txt(Math.Round(v, 1)) + " cm" : "—")}");
                foreach (var h in md.Histograma.Take(8))
                    sb.AppendLine($"   {Num.Txt(h.Cm)} cm ×{h.N} linhas — {p.VigasDoComprimento(h.Cm)}");
                foreach (var a in p.Avisos.Concat(md.Avisos)) sb.AppendLine("   ! " + a);
            }
            return sb.ToString();
        }
    }

    public IReadOnlyList<TipoPisoLP> Tipos() => Marca.Pisos.GroupBy(p => p.TipoId)
        .Select(g => new TipoPisoLP(g.Key, g.First().Tipo, g.First().NCabosAtual, g.First().DiametroAtualMm, g.First().VaoParametroCm,
                                    g.First().Sc, g.First().Lp,
                                    g.First().NAlveolosAtual, g.First().CompAlveolosAtualCm, g.First().TipoAlveolosAtualCm,
                                    g.Select(p => p.Id).ToList(), g.First().TaxaCaAtual)).ToList();

    /// <summary>JA5: pisos da marca que estão num tipo com alvéolos preenchidos.</summary>
    public bool EmTipoComAlveolos => Marca.Pisos.Any(p => p.NAlveolosAtual is int n && n > 0);

    public IReadOnlyList<long> IdsPisos => Marca.Pisos.Select(p => p.Id).ToList();
}

/// <summary>View-model da janela "Dimensionar lajes" (J7b).</summary>
public sealed class VmLajes : Observavel
{
    private VmMarcaLaje? _sel;
    private bool _gravarVao;
    private readonly bool _pronto;

    public ObservableCollection<VmMarcaLaje> Marcas { get; } = new();
    public string Origem { get; }


    // ---- P1 (2026-12-09): entradas salvas no projeto
    private Persistencia.SessaoEntradas? _salvas;
    public Persistencia.SessaoEntradas? Salvas
    {
        get => _salvas;
        set
        {
            _salvas = value;
            if (value is not null) value.PropertyChanged += (_, _) => Avisar(nameof(TemSalvos));
            Avisar(); Avisar(nameof(TemSalvos));
        }
    }
    public bool TemSalvos => _salvas is { Texto.Length: > 0 };
    private Comando? _voltarSel;
    public Comando VoltarSelecionadaCmd => _voltarSel ??= new Comando(
        () => { if (ChaveSelecionada() is { Length: > 0 } c) Salvas?.VoltarAoModelo(GrupoSalvo, c); },
        () => ChaveSelecionada() is { Length: > 0 } c && Salvas?.Campos(GrupoSalvo, c).Count > 0);
    public const string GrupoSalvo = "LP";
    private string ChaveSelecionada() => Selecionada?.Marca.Marca ?? "";

    public VmLajes(IEnumerable<MarcaLP> marcas, string origem)
    {
        Origem = origem;
        foreach (var m in marcas) Marcas.Add(new VmMarcaLaje(this, m));
        _sel = Marcas.FirstOrDefault();
        _pronto = true;
        Contar();
    }

    public VmMarcaLaje? Selecionada { get => _sel; set => Definir(ref _sel, value); }
    /// <summary>Gravar também o vão de cálculo em LAJE-Vão (padrão: não — as vigas leem esse parâmetro; decisão provisória J18).</summary>
    public bool GravarVao { get => _gravarVao; set { if (Definir(ref _gravarVao, value)) Contar(); } }

    public int NPassa => Marcas.Count(m => m.Passou);
    public int NGravar => Plano().Count(g => g.Muda);
    public string Resumo => $"{Marcas.Count} marca(s): {NPassa} passa(m), {Marcas.Count - NPassa} não passa(m) — {NGravar} tipo(s) de piso a gravar";
    public string TextoAplicar => $"Aplicar ({NGravar})";

    public void Contar()
    {
        if (!_pronto) return;
        foreach (var n in new[] { nameof(NPassa), nameof(NGravar), nameof(Resumo), nameof(TextoAplicar) }) Avisar(n);
    }

    public List<GravacaoTipoLP> Plano() =>
        PlanoGravacaoLP.Montar(Marcas.Where(m => m.Resultado is not null)
                                     .Select(m => new MarcaParaGravar(m.Resultado!, m.Tipos(), m.Gravar, m.AceitarTroca, m.AceitarAlveolos,
                                                                      m.AceitarContinuidade)), GravarVao);

    public List<LinhaLogLaje> Log(IReadOnlyList<GravacaoTipoLP> plano) => Marcas.Where(m => m.Resultado is not null).Select(m =>
    {
        var r = m.Resultado!;
        var gravados = plano.Where(g => g.Marca == r.Marca && g.Muda).ToList();
        var g0 = gravados.FirstOrDefault();
        string gravado = g0 is null
            ? (r.Passou ? (m.Gravar ? "sem mudança" : "não (caixa Gravar desmarcada)")
               : m.AceitarAlveolos || m.AceitarContinuidade ? "sem mudança" : "não (NÃO PASSA, troca de LP / continuidade / alvéolos não aceitos)")
            : $"{gravados.Count} tipo(s): " + (g0.TrocaLp ? $"{g0.LpAntes} → {g0.LpNova}, " : "") +
              $"{g0.NCabos} x {Num.Txt(g0.DiametroMm)}mm" +
              (g0.TrocaTipo ? $"pisos → tipo {g0.NomeDestino}{(g0.VoltarSemAlveolos ? " (sem alvéolos)" : "")}, " : "") +
              (m.AceitarContinuidade && r.Continuidade is { } kc ? $", continuidade P1 {Num.Txt(kc.P1)} kgf·m/m" : "") +
              (g0.MudaTaxaCa ? $", TAXA-CA {Num.Txt(g0.TaxaCa!.Value)} kg/m²" : "") +
              (g0.ComAlveolos ? $" + {g0.NAlveolos} alvéolos (tipo {Num.Txt(g0.TipoAlveolosCm!.Value)}) {Num.Txt(g0.CompAlveolosCm!.Value)} cm cada apoio" : "") +
              (g0.Sc is double s && g0.ScAntes != s ? $", LAJE-Sobrecarga {Num.Txt(g0.ScAntes ?? 0)} → {Num.Txt(s)}" : "") +
              (g0.VaoCm is double v ? $", LAJE-Vão {Num.Txt(v)}" : "");
        return new LinhaLogLaje(r.Marca, r.Lp, r.Sc, r.Capa, r.Vao * 100, r.Passou ? r.Escolha : "NÃO PASSA: " + string.Join("; ", r.Motivos),
                                r.SugestaoLp is null ? "" : $"{r.SugestaoLp} {r.SugestaoEscolha}, assento {r.AssentoAtual}→{r.AssentoSugerido}",
                                m.AceitarTroca, gravado, m.AceitarAlveolos);
    }).ToList();
}
