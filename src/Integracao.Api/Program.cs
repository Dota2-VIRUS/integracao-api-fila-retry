using Integracao.Core;

var builder = WebApplication.CreateBuilder(args);

// Simula o ERP: falha na primeira tentativa de cada pedido, aceita no retry.
var tentativasErp = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
var fila = new FilaIntegracao(envio =>
{
    var n = tentativasErp.AddOrUpdate(envio.ChaveIdempotencia, 1, (_, v) => v + 1);
    return Task.FromResult(n >= 2);
});
builder.Services.AddSingleton(fila);

var app = builder.Build();

app.MapPost("/envios", (Envio envio, FilaIntegracao f) =>
{
    var registro = f.Registrar(envio); // idempotente: mesma chave nao duplica
    return Results.Accepted($"/envios/{envio.ChaveIdempotencia}",
        new { envio.ChaveIdempotencia, Status = registro.Status.ToString() });
});

app.MapPost("/processar", async (FilaIntegracao f) =>
{
    await f.ProcessarAsync();
    var (enviados, falhas, total) = f.Conferir();
    return Results.Ok(new { enviados, falhas, totalEnviado = total });
});

app.MapGet("/conferencia", (FilaIntegracao f) =>
{
    var (enviados, falhas, total) = f.Conferir();
    return Results.Ok(new { enviados, falhas, totalEnviado = total, divergencia = falhas });
});

app.Run();
