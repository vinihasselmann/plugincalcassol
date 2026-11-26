namespace Cassol.Dimensionamento.Core.Mapeamento;

/// <summary>Resultado da votação das amostras de um lado da viga.</summary>
/// <param name="Vencedor">Marca com mais votos; null se não houve amostra ou se empatou.</param>
/// <param name="Ambiguo">Empate entre duas ou mais marcas.</param>
/// <param name="Detalhe">Marcas empatadas (ordem alfabética, separadas por ", ").</param>
public sealed record ResultadoVotacao(string? Vencedor, bool Ambiguo, string Detalhe);

/// <summary>
/// Escolha do piso apoiado em um lado da viga pela maioria das amostras — mesma regra do script
/// calcvigas-main/revit_laje_viga_dynamo (_choose_side): empate = AMBÍGUO, não grava.
/// </summary>
public static class Votacao
{
    public static ResultadoVotacao EscolherMaioria(IEnumerable<string> amostras)
    {
        var contagem = amostras.GroupBy(m => m).ToDictionary(g => g.Key, g => g.Count());
        if (contagem.Count == 0) return new ResultadoVotacao(null, false, "");
        int maior = contagem.Values.Max();
        var vencedores = contagem.Where(kv => kv.Value == maior).Select(kv => kv.Key)
                                 .OrderBy(m => m, StringComparer.Ordinal).ToList();
        return vencedores.Count == 1
            ? new ResultadoVotacao(vencedores[0], false, "")
            : new ResultadoVotacao(null, true, string.Join(", ", vencedores));
    }
}
