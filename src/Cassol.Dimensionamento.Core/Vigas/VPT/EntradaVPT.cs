namespace Cassol.Dimensionamento.Core.Vigas.VPT;

/// <summary>Camada de cordoalhas (nº e Ø mm).</summary>
public sealed record CamadaCordT
{
    public double N { get; init; }
    public double Phi { get; init; } = 12.7;
    public CamadaCordT() { }
    public CamadaCordT(double n, double phi) { N = n; Phi = phi; }
}

/// <summary>Carga pontual (M2, extensão): x em m a partir do apoio esquerdo; G1, G2, Q em tf.</summary>
public sealed record CargaPontualT
{
    public double X { get; init; }
    public double G1 { get; init; }
    public double G2 { get; init; }
    public double Q { get; init; }
    public CargaPontualT() { }
    public CargaPontualT(double x, double g1, double g2, double q) { X = x; G1 = g1; G2 = g2; Q = q; }
    public bool Ativa => G1 != 0 || G2 != 0 || Q != 0;
}

/// <summary>Camada de barras (ys cm, nº, Ø mm).</summary>
public sealed record CamadaBarraT
{
    public double Ys { get; init; }
    public double N { get; init; }
    public double Phi { get; init; }
    public CamadaBarraT() { }
    public CamadaBarraT(double ys, double n, double phi) { Ys = ys; N = n; Phi = phi; }
}

/// <summary>
/// Entradas da planilha VP-T (porte de engine/vpt_engine.py::EntradaVPT). Padrões = o exemplo salvo na planilha.
/// Nomes em snake_case no JSON (golden): vao_laje_e, b_capa, fck_cp…
/// </summary>
public sealed record EntradaVPT
{
    public string Caa { get; init; } = "II";          // C5
    public double Vao { get; init; } = 9.1;           // C6 m
    public double Fck { get; init; } = 50;            // C7
    public double Fckj { get; init; } = 35;           // C8
    public double FckCp { get; init; } = 40;          // C9
    public double Cob { get; init; } = 3;             // C10
    public double Es { get; init; } = 210000;         // C13
    public double AlfaT { get; init; } = 1.5;         // C18
    public double Bw { get; init; } = 40;             // C38
    public double H1 { get; init; } = 25;             // C39 alma (hinf)
    public double H2 { get; init; } = 10;             // C40 mísula
    public double H3 { get; init; } = 15;             // C41 mesa
    public double Hc { get; init; } = 0;              // C42
    public double Capa { get; init; } = 5;            // C46
    public double BCapa { get; init; } = 40;          // C47
    public string LajeE { get; init; } = "LP26,5";    // C67
    public double RevE { get; init; } = 200;          // F67
    public double AcdE { get; init; } = 300;          // G67
    public double VaoLajeE { get; init; } = 9.6;      // H67
    public string LajeD { get; init; } = "LP26,5";    // C68
    public double RevD { get; init; } = 200;          // F68
    public double AcdD { get; init; } = 300;          // G68
    public double VaoLajeD { get; init; } = 6.6;      // H68
    public double EngE { get; init; } = 0;            // C71
    public double EngD { get; init; } = 0;            // C72
    public double HPar { get; init; } = 0;            // C81 m
    public double Qm { get; init; } = 0;              // C124
    public string Uso { get; init; } = "garagem";     // B128
    public CamadaCordT[] Cord { get; init; } = { new(6, 12.7), new(3, 12.7), new(0, 15.2) };   // D153:E155
    public CamadaCordT CordSup { get; init; } = new(0, 9.5);                                    // D158:E158
    public double FatPs { get; init; } = 0.3;         // N158
    public double FatPi { get; init; } = 0.95;        // C160
    public double Pista { get; init; } = 100;         // M162 m
    public double Acomodacao { get; init; } = 6;      // M163 mm
    public double Pf { get; init; } = 0.21;           // C180
    public CamadaBarraT[] Barras { get; init; } = { new(5, 2, 25), new(12, 2, 20), new(18, 0, 32) };   // C188:E190
    public CamadaBarraT BarraSup { get; init; } = new(0, 2, 12.5);                                     // D193:E193
    public double FckMt { get; init; } = 35;          // H204
    public double SinfLimMt { get; init; } = 0;       // C205
    public double SinfLimElsd { get; init; } = 0;     // C223
    public double NRam { get; init; } = 2;            // C334
    public double Frete { get; init; } = 0;           // C354
    /// <summary>Até 2 cargas pontuais (M2 — extensão nossa; a planilha não calcula). Vazias = sem carga.</summary>
    public CargaPontualT[] Pontuais { get; init; } = { new(), new() };
    /// <summary>SL-c (2026-12-08) — cargas distribuídas digitadas, EXTENSÃO NOSSA (a planilha T não tem as células);
    /// convenção da I: g1 → C121, g2 → C123, q → C125. Padrão 0 = cálculo de antes.</summary>
    public double ScG1 { get; init; } = 0;            // tf/m
    public double ScG2 { get; init; } = 0;            // tf/m
    public double ScQ { get; init; } = 0;             // tf/m
}
