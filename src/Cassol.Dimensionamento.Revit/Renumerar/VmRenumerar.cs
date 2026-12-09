using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Cassol.Dimensionamento.Core.Renumerar;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.Renumerar;

/// <summary>Uma linha da janela "Renumerar elementos" (um TIPO usado no modelo).</summary>
public sealed class VmLinhaRenumerar : Observavel
{
    private readonly VmRenumerar _dono;
    private string _marca;
    private bool _incluir = true;
    private LinhaRenumerar? _r;

    public TipoLido Tipo { get; }

    public VmLinhaRenumerar(VmRenumerar dono, TipoLido tipo)
    {
        _dono = dono;
        Tipo = tipo;
        _marca = tipo.Marca;
    }

    public string Elemento => Tipo.Categoria switch { CategoriaElemento.Viga => "Viga", CategoriaElemento.Pilar => "Pilar", _ => "Laje" };
    public string Modelo => Tipo.Modelo;
    public int NPecas => Tipo.NPecas;
    public string NomeAtual => Tipo.NomeAtual;
    /// <summary>Marca de tipo (editável).</summary>
    public string Marca { get => _marca; set { if (Definir(ref _marca, value)) _dono.Recalcular(); } }
    public bool Incluir { get => _incluir; set { if (Definir(ref _incluir, value)) _dono.Contar(); } }
    public bool MarcaMudou => (_marca ?? "").Trim() != Tipo.Marca;

    public LinhaRenumerar? Resultado => _r;
    public bool TemErro => _r?.Erro is not null;
    /// <summary>Vai mudar algo no modelo (marca e/ou nome) e pode ser gravado.</summary>
    public bool Pendente => _r is not null && _r.Erro is null && (_r.Muda || MarcaMudou);
    public string NomeNovo => _r is null ? "" : _r.Erro is not null ? "✗ " + _r.Erro : _r.Muda ? _r.NomeNovo! : "= (sem mudança)";
    public string Avisos => _r is null ? "" : string.Join(" · ", _r.Avisos);
    /// <summary>"erro" | "muda" | "igual" — cor da linha.</summary>
    public string Estado => TemErro ? "erro" : Pendente ? "muda" : "igual";

    public void Definir(LinhaRenumerar r)
    {
        _r = r;
        Avisar(nameof(Resultado)); Avisar(nameof(TemErro)); Avisar(nameof(Pendente)); Avisar(nameof(NomeNovo));
        Avisar(nameof(Avisos)); Avisar(nameof(Estado)); Avisar(nameof(MarcaMudou));
    }

    /// <summary>Muda a marca sem recalcular (preenchimento automático em lote).</summary>
    internal void MarcaSemRecalcular(string m) { _marca = m; Avisar(nameof(Marca)); }
}

/// <summary>View-model da janela "Renumerar elementos" (N3, docs/11-renumerar.md).</summary>
public sealed class VmRenumerar : Observavel
{
    private readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> _ocupados;
    private bool _vigas = true, _pilares = true, _lajes = true, _pisosVazios, _carregando = true;
    private string _modelo = Todos, _busca = "", _mensagem = "";
    private VmLinhaRenumerar? _selecionada;
    public const string Todos = "Todos";

    public ObservableCollection<VmLinhaRenumerar> Linhas { get; } = new();
    public ICollectionView Vista { get; }

    public VmRenumerar(LeituraRenumerar leitura)
    {
        _ocupados = leitura.Ocupados;
        foreach (var t in leitura.Tipos.OrderBy(t => t.Categoria).ThenBy(t => Ordem(t.Modelo)).ThenBy(t => t.Marca, StringComparer.Ordinal)
                                       .ThenBy(t => t.NomeAtual, StringComparer.Ordinal))
            Linhas.Add(new VmLinhaRenumerar(this, t));
        Vista = CollectionViewSource.GetDefaultView(Linhas);
        Vista.Filter = o => o is VmLinhaRenumerar l && Passa(l);
        _carregando = false;
        Recalcular();
        PreencherVaziasCmd = new Comando(() => Automatico(true));
        RenumerarTodasCmd = new Comando(() => Automatico(false));
    }

    private static int Ordem(string m) => m switch { "L" => 0, "T" => 1, "I" => 2, "R" => 3, "J" => 4, "U" => 5, "R+PL" => 6, _ => 7 };

    public Comando PreencherVaziasCmd { get; }
    public Comando RenumerarTodasCmd { get; }

    public bool Vigas { get => _vigas; set { if (Definir(ref _vigas, value)) Vista.Refresh(); } }
    public bool Pilares { get => _pilares; set { if (Definir(ref _pilares, value)) Vista.Refresh(); } }
    public bool Lajes { get => _lajes; set { if (Definir(ref _lajes, value)) Vista.Refresh(); } }
    /// <summary>D6: mostrar pisos com LAJE-Sobrecarga vazia (in loco, terreno) — a rotina os inclui; padrão escondido.</summary>
    public bool PisosVazios { get => _pisosVazios; set { if (Definir(ref _pisosVazios, value)) { Recalcular(); Vista.Refresh(); } } }
    public IEnumerable<string> Modelos => new[] { Todos }.Concat(Linhas.Select(l => l.Modelo).Distinct().OrderBy(Ordem));
    public string Modelo { get => _modelo; set { if (Definir(ref _modelo, value)) Vista.Refresh(); } }
    public string Busca { get => _busca; set { if (Definir(ref _busca, value)) Vista.Refresh(); } }
    public VmLinhaRenumerar? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }
    public string Mensagem { get => _mensagem; set => Definir(ref _mensagem, value); }

    private bool Visivel(VmLinhaRenumerar l) => PisosVazios || !l.Tipo.SobrecargaVazia;

    private bool Passa(VmLinhaRenumerar l) =>
        Visivel(l)
        && (l.Tipo.Categoria switch { CategoriaElemento.Viga => Vigas, CategoriaElemento.Pilar => Pilares, _ => Lajes })
        && (Modelo == Todos || l.Modelo == Modelo)
        && (Busca.Length == 0 || l.NomeAtual.Contains(Busca, StringComparison.OrdinalIgnoreCase)
            || l.Marca.Contains(Busca, StringComparison.OrdinalIgnoreCase));

    /// <summary>Recalcula todas as linhas (nomes repetidos dependem das outras).</summary>
    public void Recalcular()
    {
        if (_carregando) return;
        var ativas = Linhas.Where(Visivel).ToList();
        var r = Renumerador.Avaliar(ativas.Select(l => (l.Tipo, l.Marca ?? "")).ToList(), _ocupados);
        for (int i = 0; i < ativas.Count; i++) ativas[i].Definir(r[i]);
        Contar();
    }

    public int NMuda => Linhas.Count(l => Visivel(l) && l.Pendente);
    public int NErro => Linhas.Count(l => Visivel(l) && l.TemErro);
    public int NIgual => Linhas.Count(l => Visivel(l) && !l.TemErro && !l.Pendente);
    public int NGravar => Linhas.Count(l => Visivel(l) && l.Incluir && l.Pendente);
    public string Resumo => $"{NMuda} a mudar · {NIgual} sem mudança · {NErro} com erro";
    public string TextoGravar => $"Renumerar ({NGravar})";

    public void Contar()
    {
        foreach (var n in new[] { nameof(NMuda), nameof(NErro), nameof(NIgual), nameof(NGravar), nameof(Resumo), nameof(TextoGravar) }) Avisar(n);
    }

    /// <summary>D3/D4: preenche só as vazias (true) ou renumera tudo (false). Só a coluna — grava no "Renumerar".</summary>
    private void Automatico(bool soVazias)
    {
        var ativas = Linhas.Where(Visivel).ToList();
        var novas = Renumerador.MarcasAutomaticas(ativas.Select(l => (l.Tipo, l.Marca ?? "")).ToList(), soVazias);
        foreach (var l in ativas)
            if (novas.TryGetValue(l.Tipo.Id, out var m)) l.MarcaSemRecalcular(m);
        Recalcular();
        Mensagem = novas.Count == 0 ? "nenhuma marca a preencher"
            : $"{novas.Count} marca(s) {(soVazias ? "preenchida(s)" : "renumerada(s)")} — confira e clique Renumerar para gravar";
    }

    /// <summary>Linhas a gravar (incluídas, sem erro, com mudança).</summary>
    public List<LinhaRenumerar> AGravar() =>
        Linhas.Where(l => Visivel(l) && l.Incluir && l.Pendente && l.Resultado is not null).Select(l => l.Resultado!).ToList();
}
