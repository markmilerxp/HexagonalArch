using Domain.Entities;
using Domain.Ports;
using Microsoft.Extensions.Logging;

namespace Infra.Data.Services;

public class StatusEventService(IMessageService messageService, ILogger<StatusEventService> logger)
{

    // Producer - Publica mudança de status (mensagem simples)
    public async Task PublicarMudancaStatusAsync(Guid propostaId, StatusProposta statusAnterior, StatusProposta novoStatus)
    {
        try
        {
            var evento = new
            {
                PropostaId = propostaId,
                StatusAnterior = statusAnterior.ToString(),
                NovoStatus = novoStatus.ToString(),
                Timestamp = DateTime.UtcNow,
                Evento = "MudancaStatus"
            };

            // Publica mensagem simples em uma fila única
            await messageService.PublishAsync("status", evento);
            logger.LogInformation("Evento de mudança de status publicado: {PropostaId} - {StatusAnterior} -> {NovoStatus}",
                propostaId, statusAnterior, novoStatus);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao publicar evento de mudança de status para proposta {PropostaId}", propostaId);
            throw;
        }
    }

    // Consumer - Processa mudança de status (fila única)
    public async Task ConsumirMudancaStatusAsync(string status, Func<object, Task> handler)
    {
        try
        {
            await messageService.SubscribeAsync<object>("status", handler);
            logger.LogInformation("Consumer registrado para fila de status");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao registrar consumer para fila de status");
            throw;
        }
    }
}
