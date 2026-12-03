using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Renumerar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// N2 (docs/11-renumerar.md): o nome do plugin = o da rotina Dynamo RenomearElementos.dyn, executada (código original do .dyn,
/// tests/gerar_golden_renumerar.py) sobre os 18 tipos usados do modelo real 30.352-01 + 5 variações de cada (outra marca, sem
/// marca, parâmetros +0,5/+0,125/+2,675) — 108 casos; nome e mensagem de erro idênticos.
/// </summary>
public class RenumeradorRotinaTests
{
    private static readonly JsonObject G = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", "renumerar_modelo.json")))!.AsObject();
    public static IEnumerable<object[]> Casos() => Enumerable.Range(0, G["casos"]!.AsArray().Count).Select(i => new object[] { i });

    [Theory]
    [MemberData(nameof(Casos))]
    public void Nome_igual_ao_da_rotina(int i)
    {
        var c = G["casos"]![i]!;
        var t = new TipoLido
        {
            Id = c["id"]!.GetValue<long>(), Familia = c["familia"]!.GetValue<string>(), Modelo = c["modelo"]!.GetValue<string>(),
            Categoria = Enum.Parse<CategoriaElemento>(c["categoria"]!.GetValue<string>()), NomeAtual = c["nome"]!.GetValue<string>(),
            Marca = c["marca"]!.GetValue<string>(),
            Parametros = c["parametros"]!.AsObject().ToDictionary(kv => kv.Key, kv => kv.Value is null ? (double?)null : kv.Value.GetValue<double>()),
        };
        var (nome, erro) = Renumerador.Nome(t, t.Marca);
        string rot = $"{c["variante"]} {t.NomeAtual}";
        Assert.True(c["nome_rotina"]?.GetValue<string>() == nome, $"{rot}: plugin {nome} × rotina {c["nome_rotina"]}");
        Assert.True(c["erro_rotina"]?.GetValue<string>() == erro, $"{rot}: plugin {erro} × rotina {c["erro_rotina"]}");
    }
}
