namespace Cassol.Dimensionamento.Core.Vigas.Leitura;

/// <summary>
/// Laje (piso) apoiada na viga, como lida do FloorType. Unidades da leitura: cm e kgf/m².
/// Tudo é valor inicial — o projetista confirma/edita na janela de entradas (etapa 6).
/// </summary>
public sealed record LajeLida
{
    /// <summary>Marca de tipo do piso (ex.: "LA01"); "" se vazia.</summary>
    public string Marca { get; init; } = "";
    /// <summary>Modelo do tipo (ex.: "LP26,5").</summary>
    public string Modelo { get; init; } = "";
    public double? VaoLajeCm { get; init; }          // LAJE-Vão
    public double? SobrecargaTotal { get; init; }    // LAJE-Sobrecarga = rev + acd (kgf/m²)
    public double? CapaCm { get; init; }             // camada de capeamento
    public double? EstruturaCm { get; init; }        // camada estrutural
    /// <summary>Id do elemento piso (só para relatório; 0 nos testes).</summary>
    public long Id { get; init; }

    /// <summary>Rótulo para avisos e para separar cenários (mesmo rótulo = mesma laje).</summary>
    public string Rotulo => string.IsNullOrWhiteSpace(Marca) || Marca == "0" ? $"(sem marca) id {Id}" : Marca;

    /// <summary>Modelo é uma LP da tabela da planilha (LP15…LP50).</summary>
    public bool ModeloValido => VPL.TabelasVPL.Lajes.ContainsKey(Modelo);
}

/// <summary>
/// Uma instância de viga VP-L lida do modelo (valores já convertidos para cm).
/// Lado esquerdo/direito segue o sentido da curva da viga no Revit (DetectorPisos).
/// </summary>
public sealed record VigaLida
{
    public long Id { get; init; }
    public string Marca { get; init; } = "";
    public string NomeTipo { get; init; } = "";
    public double? H { get; init; }                  // SEÇÃO-Altura
    public double? Bw { get; init; }                 // SEÇÃO-Largura
    public double? Hsup { get; init; }               // ASSENTO-Altura
    public double? AssentoLargura { get; init; }     // ASSENTO-Largura (bf = bw − este)
    public double? ComprimentoCm { get; init; }      // PEÇA-Comprimento
    public LajeLida? LajeEsquerda { get; init; }
    public LajeLida? LajeDireita { get; init; }
    /// <summary>OK | SEM_LAJE | AMBIGUO | ERRO (DetectorPisos).</summary>
    public string StatusPisos { get; init; } = "OK";
    public string MensagemPisos { get; init; } = "";

    public double? Bf => Bw is double a && AssentoLargura is double b ? a - b : null;
}
