using Integracao.Core;

int falhas = 0;
void Verificar(string nome, bool condicao)
{
    Console.WriteLine($"{(condicao ? "OK  " : "FALHA")} {nome}");
    if (!condicao) falhas++;
}

// ERP falha 1x e aceita no retry
var tentativas = new Dictionary<string, int>();
var fila = new FilaIntegracao(envio =>
{
    tentativas[envio.ChaveIdempotencia] = tentativas.GetValueOrDefault(envio.ChaveIdempotencia) + 1;
    return Task.FromResult(tentativas[envio.ChaveIdempotencia] >= 2);
});

var envio = new Envio("ped-4821", "4821", 1500m);
var r1 = fila.Registrar(envio);
var r2 = fila.Registrar(envio); // reenvio com a mesma chave
Verificar("idempotencia: mesma chave nao duplica", ReferenceEquals(r1, r2));

fila.Registrar(new Envio("ped-4822", "4822", 800m));
await fila.ProcessarAsync();
var (enviados, falhasEnvio, total) = fila.Conferir();
Verificar("retry enviou os dois pedidos", enviados == 2 && falhasEnvio == 0);
Verificar("conferencia de totais", total == 2300m);

// ERP sempre fora: vira pendencia visivel, nao some
var filaFora = new FilaIntegracao(_ => Task.FromResult(false), maxTentativas: 2);
filaFora.Registrar(new Envio("ped-9999", "9999", 100m));
await filaFora.ProcessarAsync();
Verificar("falha definitiva fica visivel", filaFora.Conferir().Falhas == 1);

Console.WriteLine(falhas == 0 ? "Todos os testes passaram." : $"{falhas} teste(s) falharam.");
return falhas;
