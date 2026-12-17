using System.Collections.Concurrent;

namespace Integracao.Core;

/// <summary>Envio para o sistema externo (ex.: ERP), identificado por chave unica.</summary>
public sealed record Envio(string ChaveIdempotencia, string PedidoId, decimal Valor);

public enum StatusEnvio { NaFila, Enviado, Falhou }

public sealed class RegistroEnvio
{
    public required Envio Envio { get; init; }
    public StatusEnvio Status { get; set; } = StatusEnvio.NaFila;
    public int Tentativas { get; set; }
}

/// <summary>
/// Fila de integracao com idempotencia, retry e conferencia de totais.
/// Processo: registrar -> enfileirar -> reprocessar -> conferir -> avisar.
/// </summary>
public sealed class FilaIntegracao
{
    private readonly ConcurrentDictionary<string, RegistroEnvio> _registros = new();
    private readonly Func<Envio, Task<bool>> _enviarAoErp;
    private readonly int _maxTentativas;

    public FilaIntegracao(Func<Envio, Task<bool>> enviarAoErp, int maxTentativas = 3)
    {
        _enviarAoErp = enviarAoErp;
        _maxTentativas = maxTentativas;
    }

    /// <summary>Registra e enfileira. Mesma chave = mesmo envio, nunca duplica.</summary>
    public RegistroEnvio Registrar(Envio envio) =>
        _registros.GetOrAdd(envio.ChaveIdempotencia, _ => new RegistroEnvio { Envio = envio });

    /// <summary>Processa a fila com retry. Timeout do ERP nao perde o envio.</summary>
    public async Task ProcessarAsync()
    {
        foreach (var registro in _registros.Values.Where(r => r.Status == StatusEnvio.NaFila))
        {
            while (registro.Tentativas < _maxTentativas && registro.Status == StatusEnvio.NaFila)
            {
                registro.Tentativas++;
                if (await _enviarAoErp(registro.Envio))
                    registro.Status = StatusEnvio.Enviado;
            }
            if (registro.Status == StatusEnvio.NaFila)
                registro.Status = StatusEnvio.Falhou; // pendencia visivel, nao silencio
        }
    }

    /// <summary>Conferencia: totais enviados x recebidos e divergencias.</summary>
    public (int Enviados, int Falhas, decimal TotalEnviado) Conferir()
    {
        var enviados = _registros.Values.Where(r => r.Status == StatusEnvio.Enviado).ToList();
        return (enviados.Count,
                _registros.Values.Count(r => r.Status == StatusEnvio.Falhou),
                enviados.Sum(r => r.Envio.Valor));
    }
}
