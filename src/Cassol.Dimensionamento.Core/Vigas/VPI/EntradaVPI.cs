namespace Cassol.Dimensionamento.Core.Vigas.VPI;

/// <summary>Camada de cordoalhas (nº e Ø mm).</summary>
public sealed record CamadaCordI
{
    public double N { get; init; }
    public double Phi { get; init; } = 12.7;
    public CamadaCordI() { }
    public CamadaCordI(double n, double phi) { N = n; Phi = phi; }
}

/// <summary>Carga pontual (M2, extensão): x em m a partir do apoio esquerdo; G1, G2, Q em tf.</summary>
public sealed record CargaPontualI
{
    public double X { get; init; }
    public double G1 { get; init; }
    public double G2 { get; init; }
    public double Q { get; init; }
    public CargaPontualI() { }
    public CargaPontualI(double x, double g1, double g2, double q) { X = x; G1 = g1; G2 = g2; Q = q; }
    public bool Ativa => G1 != 0 || G2 != 0 || Q != 0;
}

/// <summary>Camada de barras (ys cm, nº, Ø mm).</summary>
public sealed record CamadaBarraI
{
    public double Ys { get; init; }
    public double N { get; init; }
    public double Phi { get; init; }
    public CamadaBarraI() { }
    public CamadaBarraI(double ys, double n, double phi) { Ys = ys; N = n; Phi = phi; }
}

/// <summary>
/// Entradas da planilha VP-I (porte de engine/vpi_engine.py::EntradaVPI). Padrões = o caso salvo na planilha
/// (VIGA 01, I3-90x50). Nomes em snake_case no JSON (golden): alfa_sec, b_capa, sc_g1, vao_laje_e…
/// </summary>
public sealed record EntradaVPI
{
    public string Caa { get; init; } = "II";          // C5
    public double Vao { get; init; } = 9.5;           // C6 m
    public double Fck { get; init; } = 50;            // C7
    public double Fckj { get; init; } = 35;           // C8
    public double FckCp { get; init; } = 40;          // C9
    public double Cob { get; init; } = 2.5;           // C10
    public double Es { get; init; } = 210000;         // C13
    public double AlfaSec { get; init; } = 1.3;       // C19
    public double Bs { get; init; } = 50;             // C41 mesa superior
    public double Bw { get; init; } = 50;             // C42 mesa inferior (b do catálogo)
    public double Ba { get; init; } = 20;             // C43 alma
    public double H1 { get; init; } = 10;             // C44
    public double H2 { get; init; } = 8;              // C45
    public double H3 { get; init; } = 54;             // C46
    public double H4 { get; init; } = 8;              // C47
    public double H5 { get; init; } = 10;             // C48
    public double Capa { get; init; } = 10;           // C51
    public double BCapa { get; init; } = 170;         // C52
    public double ScG1 { get; init; } = 0;            // C56 tf/m
    public double ScG2 { get; init; } = 0;            // C57 tf/m
    public double ScQ { get; init; } = 0;             // C58 tf/m
    public string LajeE { get; init; } = "LP20";      // C63
    public double RevE { get; init; } = 200;          // F63
    public double AcdE { get; init; } = 800;          // G63
    public double VaoLajeE { get; init; } = 7.8;      // H63
    public string LajeD { get; init; } = "LP20";      // C64
    public double RevD { get; init; } = 200;          // F64
    public double AcdD { get; init; } = 800;          // G64
    public double VaoLajeD { get; init; } = 7.8;      // H64
    public double EngE { get; init; } = 0;            // C67
    public double EngD { get; init; } = 0;            // C68
    public double HPar { get; init; } = 0;            // C76 m
    public double Qm { get; init; } = 0;              // C115
    public string Uso { get; init; } = "comercial";   // B121
    public CamadaCordI[] Cord { get; init; } = { new(8, 12.7), new(3, 12.7), new(0, 12.7) };   // D147:E149
    public CamadaCordI CordSup { get; init; } = new(2, 9.5);                                    // D152:E152
    public double FatPs { get; init; } = 0.55;        // O152
    public double FatPi { get; init; } = 0.95;        // C154
    public double Pista { get; init; } = 100;         // N156 m
    public double Acomodacao { get; init; } = 6;      // N157 mm
    public double Pf { get; init; } = 0.21;           // C173
    public CamadaBarraI[] Barras { get; init; } = { new(4, 2, 25), new(8, 0, 25), new(15, 0, 32) };   // C181:E183
    public CamadaBarraI BarraSup { get; init; } = new(0, 2, 10);                                      // D186:E186
    public double FckMt { get; init; } = 35;          // H197
    public double SinfLimMt { get; init; } = 0;       // C198
    public double SinfLimElsd { get; init; } = 0;     // C216
    public double NRam { get; init; } = 2;            // C329
    /// <summary>Até 2 cargas pontuais (M2 — extensão nossa; a planilha não calcula). Vazias = sem carga.</summary>
    public CargaPontualI[] Pontuais { get; init; } = { new(), new() };
}
