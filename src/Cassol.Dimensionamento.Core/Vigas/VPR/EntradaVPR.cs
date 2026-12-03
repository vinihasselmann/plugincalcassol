// CÓPIA da VP-L (Core/Vigas/VPL/EntradaVPL.cs) para a viga R — fase R3, 2026-12-03. A L não pode mudar (usuário):
// duplicata independente, porte de engine/vpr_engine.py. Diferenças: nomes (VPR/…R), linha "0" das lajes, padrões da R.
namespace Cassol.Dimensionamento.Core.Vigas.VPR;

/// <summary>Carga pontual sobre a viga (C44/C45).</summary>
public sealed record CargaPontualR
{
    public double X { get; init; }      // m  (C44/C45)
    public double G1 { get; init; }     // tf (D)
    public double G2 { get; init; }     // tf (E)
    public double Q { get; init; }      // tf (F)
}

/// <summary>Camada de cordoalhas.</summary>
public sealed record CamadaCordR
{
    public CamadaCordR() { }
    public CamadaCordR(double n, double phi) { N = n; Phi = phi; }
    public double N { get; init; }              // número de cordoalhas
    public double Phi { get; init; } = 12.7;    // mm
}

/// <summary>Camada de barras passivas.</summary>
public sealed record CamadaBarraR
{
    public CamadaBarraR() { }
    public CamadaBarraR(double ys, double n, double phi) { Ys = ys; N = n; Phi = phi; }
    public double Ys { get; init; }     // cm (posição a partir da face inferior)
    public double N { get; init; }
    public double Phi { get; init; }    // mm
}

/// <summary>
/// Entradas da planilha VP-L (aba VP-L). Unidades da planilha: cm, m, MPa, kgf/m², tf.
/// Valores padrão = os da planilha. Nomes JSON em snake_case iguais ao motor Python.
/// </summary>
public sealed record EntradaVPR
{
    // Geral
    public string Caa { get; init; } = "II";        // C2
    public double Vao { get; init; } = 5.29;        // C3  m
    public double Fck { get; init; } = 50;          // C4  MPa
    public double Fckj { get; init; } = 35;         // C5  MPa
    public double FckCp { get; init; } = 40;        // C6  MPa (capa)
    public double Cob { get; init; } = 2.5;         // C7  cm
    public double Es { get; init; } = 210000;       // C10 MPa
    public double AlfaT { get; init; } = 1.5;       // C15
    // Seção
    public double Bw { get; init; } = 20;           // C29 cm
    public double Bf { get; init; } = 20;           // C30 cm
    public double BCapa { get; init; } = 0;         // C31 cm
    public double H { get; init; } = 50;            // C32 cm
    public double Capa { get; init; } = 0;          // C33 cm
    public double Hs { get; init; } = 0;            // C34 cm
    // Laje apoiada ao longo da viga
    public string Laje { get; init; } = "0";        // C39
    public double Rev { get; init; } = 0;           // F39 kgf/m²
    public double Acd { get; init; } = 0;           // G39 kgf/m²
    public double VaoLaje { get; init; } = 0;       // H39 m
    // Cargas pontuais (2)
    public CargaPontualR[] Pontuais { get; init; } = { new(), new() };
    public double HPar { get; init; } = 0;          // C47 m (parede sobre a viga)
    public string Uso { get; init; } = "residencial"; // B81
    // Cordoalhas inferiores (3 camadas) e superior
    public CamadaCordR[] Cord { get; init; } = { new(0, 12.7), new(0.01, 12.7), new(0, 12.7) };   // R: 0,01 na cam 2
    public CamadaCordR CordSup { get; init; } = new(0, 9.5);
    public double FatPi { get; init; } = 0.95;      // C103
    public double Dpi { get; init; } = 0.2;         // C109 perda estimada inferior
    public double Dps { get; init; } = 0.1;         // C112 perda estimada superior
    public double FckMt { get; init; } = 35;        // H128 MPa (montagem)
    // Barras passivas inferiores (3 camadas) e superior
    public CamadaBarraR[] Barras { get; init; } = { new(8, 2, 10), new(13, 0, 25), new(0, 0, 20) };
    public CamadaBarraR BarraSup { get; init; } = new(0, 2, 10);   // ys calculado
    public double Frete { get; init; } = 0;         // C243
}
