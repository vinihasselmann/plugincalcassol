using System.Collections.ObjectModel;
using System.Text;
using Cassol.Dimensionamento.Core.LajeAlveolar;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.LajeAlveolar;

/// <summary>Uma Marca de tipo de laje na janela "Dimensionar lajes" (J7b). Vão, SC e capa editáveis; resultado ao vivo.</summary>
public sealed class VmMarcaLaje : Observavel
{
    private readonly VmLajes _dono;
    private string _vao, _sc, _capa;
    private bool _gravar, _aceitarTroca;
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
            return v.Count == 0 ? "—" : Num.Txt(Math.Round(v.Max(), 1));
        }
    }
    public string LajeVao => Marca.Pisos.Select(p => p.VaoParametroCm).FirstOrDefault(x => x is not null) is double lv ? Num.Txt(lv) : "—";
    public string CabosAtuais =>
        Marca.Pisos[0].NCabosAtual is int n && Marca.Pisos[0].DiametroAtualMm is double d ? $"{n} x {Num.Txt(d)}mm" : "—";

    /// <summary>Vão de cálculo (cm) — inicial = maior vão medido; editável.</summary>
    public string VaoCm { get => _vao; set { if (Definir(ref _vao, value)) Recalcular(); } }
    public string Sc { get => _sc; set { if (Definir(ref _sc, value)) Recalcular(); } }
    public string Capa { get => _capa; set { if (Definir(ref _capa, value)) Recalcular(); } }

    public ResultadoMarcaLP? Resultado => _r;
    public bool Passou => _r?.Passou == true;
    public bool TemSugestao => _r?.SugestaoLp is not null;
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
    public bool AceitarTroca { get => _aceitarTroca && TemSugestao; set { if (Definir(ref _aceitarTroca, value)) _dono.Contar(); } }

    private void Recalcular()
    {
        _erro = "";
        _r = null;
        if (!Num.TryLer(_vao, out var vao) || vao <= 0) _erro = "vão inválido";
        else if (!Num.TryLer(_sc, out var sc) || sc < 0) _erro = "sobrecarga inválida";
        else if (!Num.TryLer(_capa, out var capa) || capa < 0) _erro = "capa inválida";
        else
        {
            try { _r = OtimizadorLP.DimensionarMarca(Marca.Marca, Lp, sc, capa, new[] { vao / 100 }); }
            catch (Exception ex) { _erro = ex.Message; }
        }
        foreach (var n in new[] { nameof(Resultado), nameof(Passou), nameof(TemSugestao), nameof(ResultadoTexto), nameof(Motivo),
                                  nameof(Sugestao), nameof(Estado), nameof(Gravar), nameof(AceitarTroca), nameof(Detalhes) })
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
                foreach (var a in _r.Avisos) sb.AppendLine("! " + a);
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
                                    g.First().Sc, g.First().Lp)).ToList();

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
                                     .Select(m => new MarcaParaGravar(m.Resultado!, m.Tipos(), m.Gravar, m.AceitarTroca)), GravarVao);

    public List<LinhaLogLaje> Log(IReadOnlyList<GravacaoTipoLP> plano) => Marcas.Where(m => m.Resultado is not null).Select(m =>
    {
        var r = m.Resultado!;
        var gravados = plano.Where(g => g.Marca == r.Marca && g.Muda).ToList();
        var g0 = gravados.FirstOrDefault();
        string gravado = g0 is null
            ? (r.Passou ? (m.Gravar ? "sem mudança" : "não (caixa Gravar desmarcada)") : "não (NÃO PASSA, troca de LP não aceita)")
            : $"{gravados.Count} tipo(s): " + (g0.TrocaLp ? $"{g0.LpAntes} → {g0.LpNova}, " : "") +
              $"{g0.NCabos} x {Num.Txt(g0.DiametroMm)}mm" +
              (g0.Sc is double s && g0.ScAntes != s ? $", LAJE-Sobrecarga {Num.Txt(g0.ScAntes ?? 0)} → {Num.Txt(s)}" : "") +
              (g0.VaoCm is double v ? $", LAJE-Vão {Num.Txt(v)}" : "");
        return new LinhaLogLaje(r.Marca, r.Lp, r.Sc, r.Capa, r.Vao * 100, r.Passou ? r.Escolha : "NÃO PASSA: " + string.Join("; ", r.Motivos),
                                r.SugestaoLp is null ? "" : $"{r.SugestaoLp} {r.SugestaoEscolha}, assento {r.AssentoAtual}→{r.AssentoSugerido}",
                                m.AceitarTroca, gravado);
    }).ToList();
}
