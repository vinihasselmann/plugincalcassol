// CÓPIA da VP-L (Core/Vigas/VPL/EntradaVPL.cs) para a viga calha J — fase CL4, 2026-12-08. A L não pode mudar (usuário):
// duplicata independente, porte de engine/vpj_engine.py. Diferenças (marcadas "J:"): canal, lajes dos 2 lados (só carga), SC, água, bf.eq = bf.
namespace Cassol.Dimensionamento.Core.Vigas.VPJ;

/// <summary>Carga pontual sobre a viga (C44/C45).</summary>
public sealed record CargaPontualJ
{
    public double X { get; init; }      // m  (C44/C45)
    public double G1 { get; init; }     // tf (D)
    public double G2 { get; init; }     // tf (E)
    public double Q { get; init; }      // tf (F)
}

/// <summary>Camada de cordoalhas.</summary>
public sealed record CamadaCordJ
{
    public CamadaCordJ() { }
    public CamadaCordJ(double n, double phi) { N = n; Phi = phi; }
    public double N { get; init; }              // número de cordoalhas
    public double Phi { get; init; } = 12.7;    // mm
}

/// <summary>Camada de barras passivas.</summary>
public sealed record CamadaBarraJ
{
    public CamadaBarraJ() { }
    public CamadaBarraJ(double ys, double n, double phi) { Ys = ys; N = n; Phi = phi; }
    public double Ys { get; init; }     // cm (posição a partir da face inferior)
    public double N { get; init; }
    public double Phi { get; init; }    // mm
}

/// <summary>
/// Entradas da planilha VP-J (aba VP-J — cópia da VP-L). Unidades da planilha: cm, m, MPa, kgf/m², tf.
/// Valores padrão = os da planilha. Nomes JSON em snake_case iguais ao motor Python.
/// </summary>
public sealed record EntradaVPJ
{
    // Geral
    public string Caa { get; init; } = "II";        // C2
    public double Vao { get; init; } = 10.99;       // C3  m
    public double Fck { get; init; } = 50;          // C4  MPa
    public double Fckj { get; init; } = 35;         // C5  MPa
    public double FckCp { get; init; } = 40;        // C6  MPa (capa)
    public double Cob { get; init; } = 2.5;         // C7  cm
    public double Es { get; init; } = 210000;       // C10 MPa
    public double AlfaT { get; init; } = 1.5;       // C15
    // Seção
    public double Bw { get; init; } = 40;           // C29 cm
    public double BCapa { get; init; } = 0;         // C31 cm
    public double H { get; init; } = 60;            // C32 cm  (J: lado MENOR)
    public double Capa { get; init; } = 0;          // C33 cm
    public double Hs { get; init; } = 0;            // C34 cm
    // J: canal e lado maior (K38:K41)
    public double CanalTopo { get; init; } = 24;    // K38 cm
    public double CanalFundo { get; init; } = 22;   // K39 cm
    public double CanalProf { get; init; } = 18;    // K40 cm
    public double HMaior { get; init; } = 60;       // K41 cm
    // J: lajes apoiadas ao longo da calha, só como carga (J1, 2026-12-09) — esquerda C39:H39, direita C41:H41; "0" = sem laje
    public string LajeE { get; init; } = "LP20";    // C39
    public double RevE { get; init; } = 200;        // F39 kgf/m²
    public double AcdE { get; init; } = 300;        // G39 kgf/m²
    public double VaoLajeE { get; init; } = 7.5;    // H39 m
    public string LajeD { get; init; } = "0";       // C41
    public double RevD { get; init; } = 0;          // F41 kgf/m²
    public double AcdD { get; init; } = 0;          // G41 kgf/m²
    public double VaoLajeD { get; init; } = 0;      // H41 m
    public double CapaLaje { get; init; } = 5;      // K43 cm (E39 = E41 = (capa + 1)·25)
    // J: cargas distribuídas digitadas (convenção da I): g1 → C77, g2 → C78 (fora de E78), q → C79
    public double ScG1 { get; init; }               // K44 tf/m
    public double ScG2 { get; init; }               // K45 tf/m
    public double ScQ { get; init; }                // K46 tf/m
    // Cargas pontuais (2)
    public CargaPontualJ[] Pontuais { get; init; } = { new(), new() };
    public double HPar { get; init; } = 0;          // C47 m (parede sobre a viga)
    public string Uso { get; init; } = "comercial"; // B81
    // Cordoalhas inferiores (3 camadas) e superior
    public CamadaCordJ[] Cord { get; init; } = { new(6, 12.7), new(0, 12.7), new(0, 12.7) };
    public CamadaCordJ CordSup { get; init; } = new(0, 9.5);
    public double FatPi { get; init; } = 0.95;      // C103
    public double Dpi { get; init; } = 0.2;         // C109 perda estimada inferior
    public double Dps { get; init; } = 0.1;         // C112 perda estimada superior
    public double FckMt { get; init; } = 35;        // H128 MPa (montagem)
    // Barras passivas inferiores (3 camadas) e superior
    public CamadaBarraJ[] Barras { get; init; } = { new(8, 2, 16), new(13, 2, 12.5), new(0, 0, 0) };
    public CamadaBarraJ BarraSup { get; init; } = new(0, 0, 12.5);   // ys calculado
    public double Frete { get; init; } = 0;         // C243
}
