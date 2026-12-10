using System.Collections;
using System.Reflection;
using System.Text.Json.Nodes;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Persistencia;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.Persistencia;

/// <summary>Uma coisa cujas entradas são guardadas no projeto: uma marca (grupo + marca) ou uma configuração.</summary>
public interface IRastreador
{
    string Grupo { get; }
    string Chave { get; }
    bool EhConfig { get; }
    /// <summary>Campos que vieram do salvo na última restauração (vazio = tudo do modelo).</summary>
    IReadOnlyList<string> CamposSalvos { get; }
    void Restaurar(DocEntradasSalvas d, List<string> avisos);
    void Coletar(DocEntradasSalvas d);
    void VoltarAoModelo();
}

/// <summary>Marca cuja janela troca um registro inteiro (EntradasMarca*): referência = o registro logo depois de criar o
/// view-model (valores do modelo); salvo = diferença do registro atual para a referência.</summary>
public sealed class RastreadorRegistro<T> : IRastreador
{
    private readonly Func<T> _obter;
    private readonly Action<T> _carregar;
    private readonly T _modelo;
    private List<string> _campos = new();

    public RastreadorRegistro(string grupo, string chave, Func<T> obter, Action<T> carregar)
    {
        Grupo = grupo; Chave = chave; _obter = obter; _carregar = carregar;
        _modelo = obter();
    }

    public string Grupo { get; }
    public string Chave { get; }
    public bool EhConfig => false;
    public IReadOnlyList<string> CamposSalvos => _campos;

    public void Restaurar(DocEntradasSalvas d, List<string> avisos)
    {
        _campos = new();
        if (d.Marca(Grupo, Chave) is not { } diff) return;
        var av = new List<string>();
        try { _carregar(DiffJson.AplicarEm(_modelo, diff, _campos, av)); }
        catch (Exception ex) { _campos.Clear(); av.Add($"valores salvos ilegíveis ({ex.Message}) — ignorados"); _carregar(_modelo); }
        avisos.AddRange(av.Select(a => $"{Grupo} {Chave}: {a}"));
    }

    public void Coletar(DocEntradasSalvas d) => d.DefinirMarca(Grupo, Chave, DiffJson.DiferencaDe(_modelo, _obter()));

    public void VoltarAoModelo() { _carregar(_modelo); _campos = new(); }
}

/// <summary>Objeto de tela com propriedades públicas texto/bool editáveis (linha da W, marca de laje, configuração do
/// otimizador, obra). Listas de Ø (Phis) entram como a lista dos Ø marcados.</summary>
public sealed class RastreadorPropriedades : IRastreador
{
    private readonly object _alvo;
    private readonly PropertyInfo[] _props;
    private readonly PropertyInfo? _phis;
    private readonly JsonObject _modelo;
    private List<string> _campos = new();

    public RastreadorPropriedades(object alvo, string grupo, string chave, bool config, bool incluirBool, params string[] somente)
    {
        _alvo = alvo; Grupo = grupo; Chave = chave; EhConfig = config;
        _props = alvo.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetMethod!.IsPublic && p.CanWrite && p.SetMethod!.IsPublic && p.GetIndexParameters().Length == 0
                        && (p.PropertyType == typeof(string) || (incluirBool && p.PropertyType == typeof(bool)))
                        && (somente.Length == 0 || somente.Contains(p.Name)))
            .ToArray();
        _phis = config ? alvo.GetType().GetProperty("Phis") : null;
        _modelo = Ler();
    }

    public string Grupo { get; }
    public string Chave { get; }
    public bool EhConfig { get; }
    public IReadOnlyList<string> CamposSalvos => _campos;
    /// <summary>Campo calculado automaticamente agora (ex.: γM, P1 da laje) — não é guardado como digitado.</summary>
    public Func<string, bool>? Automatico { get; init; }

    private JsonObject Ler()
    {
        var o = new JsonObject();
        foreach (var p in _props)
            o[p.Name] = p.PropertyType == typeof(bool) ? JsonValue.Create((bool)p.GetValue(_alvo)!) : JsonValue.Create((string?)p.GetValue(_alvo) ?? "");
        if (_phis?.GetValue(_alvo) is IEnumerable lista)
            o["Phis"] = new JsonArray(lista.OfType<VmConfig.OpcaoPhi>().Where(x => x.Selecionado).Select(x => (JsonNode?)JsonValue.Create(x.Phi)).ToArray());
        return o;
    }

    private void Escrever(JsonObject o, List<string> campos, List<string> avisos)
    {
        foreach (var (k, v) in o)
        {
            try
            {
                if (k == "Phis" && _phis?.GetValue(_alvo) is IEnumerable lista && v is JsonArray arr)
                {
                    var sel = arr.Select(x => x!.GetValue<double>()).ToHashSet();
                    foreach (var x in lista.OfType<VmConfig.OpcaoPhi>()) x.Selecionado = sel.Contains(x.Phi);
                    campos.Add(k);
                    continue;
                }
                var p = _props.FirstOrDefault(x => x.Name == k);
                if (p is null) { avisos.Add($"campo salvo \"{k}\" não existe mais — ignorado"); continue; }
                p.SetValue(_alvo, p.PropertyType == typeof(bool) ? v!.GetValue<bool>() : v?.GetValue<string>() ?? "");
                campos.Add(k);
            }
            catch (Exception ex) { avisos.Add($"campo salvo \"{k}\" ilegível ({ex.Message}) — ignorado"); }
        }
    }

    private JsonObject? Salvo(DocEntradasSalvas d) =>
        EhConfig ? (d.Config.TryGetValue(Chave, out var c) ? c : null) : d.Marca(Grupo, Chave);

    public void Restaurar(DocEntradasSalvas d, List<string> avisos)
    {
        _campos = new();
        if (Salvo(d) is not { } diff) return;
        var av = new List<string>();
        Escrever(diff, _campos, av);
        avisos.AddRange(av.Select(a => $"{Grupo} {Chave}: {a}"));
    }

    public void Coletar(DocEntradasSalvas d)
    {
        var diff = DiffJson.Diferenca(_modelo, Ler());
        if (Automatico is { } auto) foreach (var k in diff.Select(kv => kv.Key).Where(auto).ToList()) diff.Remove(k);
        if (EhConfig) d.DefinirConfig(Chave, diff); else d.DefinirMarca(Grupo, Chave, diff);
    }

    public void VoltarAoModelo() { Escrever(_modelo, new(), new()); _campos = new(); }
}

/// <summary>
/// Sessão de uma janela: lê o salvo do projeto, reaplica nas marcas presentes (marca que sumiu do modelo fica guardada, sem
/// efeito) e grava de volta. Texto para a janela: quais marcas/configurações vieram do salvo.
/// </summary>
public sealed class SessaoEntradas : Observavel
{
    private readonly Document _doc;
    private readonly DocEntradasSalvas _salvo;
    private readonly List<IRastreador> _r = new();
    private readonly List<string> _avisos = new();
    private string _texto = "";

    public SessaoEntradas(Document doc)
    {
        _doc = doc;
        _salvo = ArmazenamentoEntradas.Ler(doc);
        VoltarTudoCmd = new Comando(VoltarTudo, () => _r.Any(x => x.CamposSalvos.Count > 0));
    }

    public Comando VoltarTudoCmd { get; }
    public string Texto { get => _texto; private set => Definir(ref _texto, value); }
    public bool TemSalvos => _r.Any(x => x.CamposSalvos.Count > 0);
    public IReadOnlyList<IRastreador> Rastreadores => _r;

    public void Add(IRastreador r) => _r.Add(r);

    /// <summary>Inclui depois da restauração geral (ex.: soluções manuais, que dependem das linhas do dimensionamento) e
    /// restaura só esses — as entradas já mexidas na janela não voltam ao salvo.</summary>
    public void AdicionarERestaurar(IEnumerable<IRastreador> novos)
    {
        foreach (var r in novos) { _r.Add(r); r.Restaurar(_salvo, _avisos); }
        Atualizar();
    }

    /// <summary>Reaplica o salvo: obra → configurações → marcas (ordem de inclusão).</summary>
    public void Restaurar()
    {
        _avisos.Clear();
        foreach (var r in _r.OrderBy(x => x.EhConfig ? 0 : 1)) r.Restaurar(_salvo, _avisos);
        Atualizar();
    }

    public IReadOnlyList<string> Campos(string grupo, string chave) =>
        _r.FirstOrDefault(x => x.Grupo == grupo && x.Chave == chave)?.CamposSalvos ?? Array.Empty<string>();

    public void VoltarAoModelo(string grupo, string chave)
    {
        foreach (var r in _r.Where(x => x.Grupo == grupo && x.Chave == chave)) r.VoltarAoModelo();
        Atualizar();
    }

    private void VoltarTudo()
    {
        foreach (var r in _r) r.VoltarAoModelo();
        Atualizar();
    }

    private void Atualizar()
    {
        var com = _r.Where(x => x.CamposSalvos.Count > 0).ToList();
        string t = com.Count == 0 ? ""
            : "Entradas salvas no projeto aplicadas (valem sobre o modelo): " +
              string.Join("; ", com.Select(x => $"{(x.EhConfig ? x.Chave : $"{x.Grupo} {x.Chave}")} ({string.Join(", ", x.CamposSalvos.Take(6))}{(x.CamposSalvos.Count > 6 ? ", …" : "")})"));
        if (_avisos.Count > 0) t += (t.Length > 0 ? "\n" : "") + string.Join("\n", _avisos);
        Texto = t;
        Avisar(nameof(TemSalvos));
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Coleta todas as diferenças e grava no projeto. Retorna "" ou o erro.</summary>
    public string Gravar()
    {
        foreach (var r in _r) r.Coletar(_salvo);
        return ArmazenamentoEntradas.Gravar(_doc, _salvo);
    }
}
