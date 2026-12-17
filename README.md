# Integracao API com Fila, Idempotencia e Retry

Exemplo de portfolio de **Antonio Dhionatan Rodrigues Medeiros** — desenvolvedor de sistemas
(React, Angular, C#/.NET, PHP/Laravel), sustentacao e modernizacao de legados.

## O problema

Integracao que cai no meio do turno nao pode virar retrabalho no fim dele.
Timeout do ERP, reenvio duplicado e divergencia silenciosa sao os tres jeitos
classicos de uma integracao perder dado sem ninguem perceber.

## O processo (com exemplo em cada etapa)

1. **Registrar** — cada envio com chave unica de idempotencia: pedido #4821, chave `ped-4821`.
2. **Enfileirar** — o ERP deu timeout? O envio fica na fila, nao some, e o usuario segue trabalhando.
3. **Reprocessar** — retry com a mesma chave: se ja existia do outro lado, nada duplica.
4. **Conferir** — totais dos dois lados batendo: enviados, falhas e valor total.
5. **Avisar** — pendencia visivel (`Falhou`) antes de virar problema, nao depois.

Integracao boa nao e a que nunca falha. E a que falha sem perder dado — e avisa.

## Arquitetura e decisoes

- `Integracao.Core`: fila, idempotencia, retry e conferencia — sem dependencia de HTTP,
  testavel isolado e reutilizavel em worker/batch.
- `Integracao.Api`: ASP.NET Core Minimal API fina sobre o core
  (`POST /envios`, `POST /processar`, `GET /conferencia`).
- Em producao a fila em memoria vira tabela/broker (ex.: fila no banco com
  `schedule:run`/worker), mantendo a mesma chave de idempotencia.

## Como rodar

```bash
dotnet run --project tests          # idempotencia, retry e conferencia
dotnet run --project src/Integracao.Api
curl -X POST localhost:5000/envios -H 'Content-Type: application/json' \
  -d '{"chaveIdempotencia":"ped-4821","pedidoId":"4821","valor":1500}'
curl -X POST localhost:5000/processar
curl localhost:5000/conferencia
```
