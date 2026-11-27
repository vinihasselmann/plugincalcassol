using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Autodesk.Revit.UI;

namespace Cassol.RevitMcp;

/// <summary>Um pedido vindo do servidor MCP (Python), executado na thread do Revit.</summary>
public sealed class Pedido
{
    public required string Ferramenta { get; init; }
    public required JsonObject Args { get; init; }
    public TaskCompletionSource<JsonNode> Resposta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

/// <summary>Fila de pedidos + IExternalEventHandler (roda dentro do contexto de API do Revit).</summary>
public sealed class Executor : IExternalEventHandler
{
    public ConcurrentQueue<Pedido> Fila { get; } = new();

    public void Execute(UIApplication app)
    {
        while (Fila.TryDequeue(out var p))
        {
            try { p.Resposta.TrySetResult(Ferramentas.Executar(app, p.Ferramenta, p.Args)); }
            catch (Exception ex) { p.Resposta.TrySetResult(Ferramentas.Erro(ex.GetType().Name + ": " + ex.Message)); }
        }
    }

    public string GetName() => "Cassol RevitMcp";
}

/// <summary>
/// Servidor TCP em 127.0.0.1. Protocolo: uma linha JSON por conexão
/// {"token": "...", "ferramenta": "...", "args": {...}} → uma linha JSON de resposta.
/// </summary>
public sealed class Servidor
{
    public const int PortaPadrao = 48731;
    private readonly Executor _executor;
    private readonly ExternalEvent _evento;
    private TcpListener? _escuta;
    private CancellationTokenSource? _cts;
    private string _token = "";

    public static string PastaConfig =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cassol", "RevitMcp");

    public Servidor(Executor executor, ExternalEvent evento) { _executor = executor; _evento = evento; }

    public void Iniciar()
    {
        _token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        int porta = PortaPadrao;
        for (int i = 0; ; i++)
        {
            try { _escuta = new TcpListener(IPAddress.Loopback, porta + i); _escuta.Start(); porta += i; break; }
            catch (SocketException) when (i < 20) { }
        }
        Directory.CreateDirectory(PastaConfig);
        File.WriteAllText(Path.Combine(PastaConfig, "config.json"),
            new JsonObject { ["porta"] = porta, ["token"] = _token, ["pid"] = Environment.ProcessId }.ToJsonString());
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => LoopAsync(_cts.Token));
    }

    public void Parar()
    {
        _cts?.Cancel();
        try { _escuta?.Stop(); } catch { }
        try { File.Delete(Path.Combine(PastaConfig, "config.json")); } catch { }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient cliente;
            try { cliente = await _escuta!.AcceptTcpClientAsync(ct); }
            catch { break; }
            _ = Task.Run(() => AtenderAsync(cliente, ct), ct);
        }
    }

    private async Task AtenderAsync(TcpClient cliente, CancellationToken ct)
    {
        using var _ = cliente;
        using var stream = cliente.GetStream();
        using var leitor = new StreamReader(stream, new UTF8Encoding(false));
        using var escritor = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
        JsonNode resposta;
        try
        {
            var linha = await leitor.ReadLineAsync(ct) ?? "";
            var req = JsonNode.Parse(linha)?.AsObject() ?? throw new InvalidDataException("pedido vazio");
            if ((string?)req["token"] != _token)
                resposta = Ferramentas.Erro("token inválido");
            else
            {
                var p = new Pedido
                {
                    Ferramenta = (string?)req["ferramenta"] ?? "",
                    Args = req["args"] as JsonObject ?? new JsonObject(),
                };
                if (p.Ferramenta == "ping")
                    resposta = new JsonObject { ["ok"] = true, ["pid"] = Environment.ProcessId };
                else
                {
                    _executor.Fila.Enqueue(p);
                    _evento.Raise();
                    // escrita espera o usuário confirmar no Revit: prazo maior
                    var prazo = TimeSpan.FromMinutes(Ferramentas.EhEscrita(p.Ferramenta) ? 10 : 2);
                    var t = await Task.WhenAny(p.Resposta.Task, Task.Delay(prazo, ct));
                    resposta = t == p.Resposta.Task ? p.Resposta.Task.Result
                        : Ferramentas.Erro("o Revit não respondeu no prazo (está ocupado ou com uma janela aberta?)");
                }
            }
        }
        catch (Exception ex) { resposta = Ferramentas.Erro(ex.Message); }
        await escritor.WriteLineAsync(resposta.ToJsonString(new JsonSerializerOptions { WriteIndented = false }));
    }
}
