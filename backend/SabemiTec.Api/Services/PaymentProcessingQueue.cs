using System.Threading.Channels;

namespace SabemiTec.Api.Services;

/// <summary>
/// Fila em memória (produtor/consumidor) usada para desacoplar a resposta rápida do
/// endpoint de webhook do processamento pesado da regra de negócio, que roda em
/// background no PaymentProcessingBackgroundService.
///
/// Observação de projeto: por ser em memória, eventos enfileirados são perdidos se o
/// processo reiniciar antes de serem processados. O registro já foi persistido em
/// LogEventosBrutos com StatusProcessamento = Pendente, então nada é perdido de fato —
/// para reprocessar após um restart bastaria uma rotina de start-up que reenfileira
/// tudo que ainda está "Pendente". Numa arquitetura de produção real, isso seria uma
/// fila durável (RabbitMQ, Azure Service Bus, etc.) em vez de Channel in-process.
/// </summary>
public class PaymentProcessingQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });

    public void Enqueue(int rawEventLogId) => _channel.Writer.TryWrite(rawEventLogId);

    public ChannelReader<int> Reader => _channel.Reader;
}
