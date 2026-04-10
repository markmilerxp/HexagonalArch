using Domain.Entities;
using Domain.Ports;
using Infra.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace Infra.Data.Adapters;

public class ContratacaoRepository(SqlServerContext context) : IContratacaoRepository
{
    public async Task<IEnumerable<Contratacao>> GetAllAsync()
    {
        return await context.Contratacoes.AsNoTracking().ToListAsync();
    }

    public async Task<Contratacao?> GetByPropostaIdAsync(Guid propostaId)
    {
        return await context.Contratacoes
            .FirstOrDefaultAsync(c => c.PropostaId == propostaId);
    }

    public async Task<Contratacao> InsertAsync(Contratacao contratacao)
    {
        if (contratacao is null)
        {
            throw new ArgumentNullException(nameof(contratacao));
        }

        context.Contratacoes.Add(contratacao);
        await context.SaveChangesAsync();
        return contratacao;
    }
}
